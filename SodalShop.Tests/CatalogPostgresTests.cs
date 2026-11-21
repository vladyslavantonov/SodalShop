using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SodaL_coursework.Controllers;
using SodaL_coursework.Data;
using SodaL_coursework.Models;
using SodaL_coursework.ViewModels;
using Xunit;

namespace SodalShop.Tests;

// Opt in only against the dedicated disposable cluster described in docs/phase-2a.md.
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SODAL_TEST_CONNECTION")))
            Skip = "Set SODAL_TEST_CONNECTION to the guarded disposable Phase 2A cluster.";
    }
}

public sealed class CatalogPostgresFixture : IAsyncLifetime
{
    public ApplicationDbContext CreateContext()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SODAL_TEST_CONNECTION"));
        if (connection.Host != "127.0.0.1" || connection.Port != 55434
            || connection.Database != "sodal_phase2a_tests" || connection.Username != "phase2a")
            throw new InvalidOperationException("Tests require the dedicated loopback:55434/sodal_phase2a_tests cluster and phase2a role.");
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection.ConnectionString).Options);
    }

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SODAL_TEST_CONNECTION"))) return;
        await using var context = CreateContext();
        if (!(await context.Database.GetAppliedMigrationsAsync()).Any())
        {
            await context.GetService<IMigrator>().MigrateAsync("20261004210425_PricingAndOrderIntegrity");
            // Insert with the actual old schema before applying Phase 2A. No current-model columns are assumed.
            await context.Database.ExecuteSqlRawAsync("""
                INSERT INTO "Products" ("Id", "Name", "Description", "Price", "IsAvailable", "IsArchived", "DiscountPercent", "CategoryId")
                VALUES (-200, 'Legacy fixture', 'Preserved description', 123.45, true, false, 35, 1);
                INSERT INTO "Orders" ("Id", "CustomerName", "PhoneNumber", "Address", "CreatedAt", "Status", "TotalAmount")
                VALUES (-200, 'Fixture customer', '+380671234567', 'Fixture address', now(), 'Completed', 80.24);
                INSERT INTO "OrderItems" ("Id", "ProductId", "OrderId", "Quantity", "PriceAtTimeOfOrder", "ProductNameSnapshot")
                VALUES (-200, -200, -200, 1, 80.24, 'Historical fixture name');
                """);
        }
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

public sealed partial class CatalogPostgresTests(CatalogPostgresFixture fixture) : IClassFixture<CatalogPostgresFixture>
{
    [PostgresFact]
    public async Task MigrationPreservesLegacyProductAndHistoricalLine()
    {
        await using var db = fixture.CreateContext();
        var product = await db.Products.SingleAsync(p => p.Id == -200);
        Assert.Null(product.BrandId);
        Assert.Null(product.SKU);
        Assert.Equal(123.45m, product.Price);
        Assert.Equal("Legacy fixture", product.Name);
        Assert.Equal(35, product.DiscountPercent);
        var line = await db.OrderItems.SingleAsync(i => i.Id == -200);
        Assert.Equal("Historical fixture name", line.ProductNameSnapshot);
        Assert.Equal(80.24m, line.PriceAtTimeOfOrder);
        Assert.Equal(80.24m, (await db.Orders.SingleAsync(o => o.Id == -200)).TotalAmount);
    }

    [PostgresFact]
    public async Task BrandAndSkuNormalizeAndDatabaseRejectsCaseInsensitiveDuplicates()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var brand = new Brand { Name = "  MSI  " };
        var product = Product(); product.Brand = brand; product.SKU = "  GPU-MSI-001  ";
        db.Products.Add(product);
        await db.SaveChangesAsync();
        Assert.Equal("MSI", brand.Name);
        Assert.Equal("GPU-MSI-001", product.SKU);
        var controller = new AdminController(db);
        Assert.IsType<ViewResult>(await controller.AddBrand(new BrandInput { Name = " mSi " }));
        Assert.False(controller.ModelState.IsValid);
        // Direct SQL also encounters the generated normalized-name index.
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("INSERT INTO \"Brands\" (\"Name\") VALUES ('msi')"));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
    }

    [PostgresFact]
    public async Task SkuUniquenessAndNullLegacyIdentifiersAreEnforced()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var first = Product(); first.SKU = "GPU-001";
        db.Products.AddRange(first, Product(), Product());
        await db.SaveChangesAsync();
        var duplicate = Product(); duplicate.SKU = "gpu-001"; db.Products.Add(duplicate);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [PostgresFact]
    public async Task DefinitionUniquenessIsScopedToCategoryAndDatabaseChecksTypes()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.AttributeDefinitions.Add(new AttributeDefinition { CategoryId = 1, Name = " VRAM ", DataType = AttributeDataType.Number });
        await db.SaveChangesAsync();
        var controller = new AdminController(db);
        Assert.IsType<ViewResult>(await controller.AddAttributeDefinition(1, new AttributeDefinitionInput { Name = "vram" }));
        Assert.False(controller.ModelState.IsValid);
        var other = new Category { Name = "Other category" };
        db.AttributeDefinitions.Add(new AttributeDefinition { Category = other, Name = "VRAM" });
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AttributeDefinitions" ("CategoryId", "Name", "DataType", "IsFilterable", "IsComparable", "SortOrder")
            VALUES (1, 'Invalid type', 99, false, false, 0)
            """));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    [PostgresFact]
    public async Task ProductControllerPersistsEditsReopensAndChangesCategoryAtomically()
    {
        // The controller owns its transactions. Fixture rows are removed explicitly at the end.
        await using var db = fixture.CreateContext();
        var category = new Category { Name = "GPU controller fixture" };
        var next = new Category { Name = "CPU controller fixture" };
        var definitions = new[]
        {
            new AttributeDefinition { Category = category, Name = "Memory Type", DataType = AttributeDataType.Text },
            new AttributeDefinition { Category = category, Name = "VRAM", DataType = AttributeDataType.Number, Unit = " GB " },
            new AttributeDefinition { Category = category, Name = "Wi-Fi", DataType = AttributeDataType.Boolean },
            new AttributeDefinition { Category = next, Name = "Socket", DataType = AttributeDataType.Text }
        };
        db.AttributeDefinitions.AddRange(definitions);
        await db.SaveChangesAsync();
        var input = new ProductInput { Name = "RTX 5070 Demo", Description = "Synthetic fixture", CategoryId = category.Id,
            Price = 1234, DiscountPercent = 35, IsAvailable = false,
            Specifications = [Row(definitions[0], "GDDR7"), Row(definitions[1], "12.125"), Row(definitions[2], "false")] };
        Assert.IsType<RedirectToActionResult>(await new AdminController(db).Create(input, null));
        var product = await db.Products.SingleAsync(p => p.CategoryId == category.Id);
        try
        {
            db.ChangeTracker.Clear();
            var reopened = Assert.IsType<ProductInput>(Assert.IsType<ViewResult>(await new AdminController(db).Edit(product.Id)).Model);
            Assert.Equal(3, reopened.Specifications.Count);
            Assert.Contains(reopened.Specifications, s => s.Value == "12.125" && s.Unit == "GB");
            Assert.Contains(reopened.Specifications, s => s.Value == "false");
            Assert.False(reopened.IsAvailable);
            reopened.Specifications.Single(s => s.AttributeDefinitionId == definitions[1].Id).Value = "16";
            Assert.IsType<RedirectToActionResult>(await new AdminController(db).Edit(product.Id, reopened, null));
            db.ChangeTracker.Clear();
            Assert.Equal(16m, (await db.ProductAttributeValues.SingleAsync(v => v.ProductId == product.Id && v.AttributeDefinitionId == definitions[1].Id)).NumberValue);
            reopened.CategoryId = next.Id;
            reopened.Specifications = [Row(definitions[3], "AM5")];
            Assert.IsType<RedirectToActionResult>(await new AdminController(db).Edit(product.Id, reopened, null));
            db.ChangeTracker.Clear();
            var onlyValue = Assert.Single(await db.ProductAttributeValues.Where(v => v.ProductId == product.Id).ToListAsync());
            Assert.Equal(definitions[3].Id, onlyValue.AttributeDefinitionId);
            Assert.Equal("AM5", onlyValue.TextValue);
            Assert.IsType<RedirectToActionResult>(await new AdminController(db).Delete(product.Id));
            db.ChangeTracker.Clear();
            Assert.True((await db.Products.FindAsync(product.Id))!.IsArchived);
            Assert.IsType<RedirectToActionResult>(await new AdminController(db).Restore(product.Id));
            db.ChangeTracker.Clear();
            Assert.False((await db.Products.FindAsync(product.Id))!.IsArchived);
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Products.Where(p => p.Id == product.Id).ExecuteDeleteAsync();
            await db.AttributeDefinitions.Where(d => d.CategoryId == category.Id || d.CategoryId == next.Id).ExecuteDeleteAsync();
            await db.Categories.Where(c => c.Id == category.Id || c.Id == next.Id).ExecuteDeleteAsync();
        }
    }

    [PostgresFact]
    public async Task ProductRejectsForeignDuplicateAndMalformedValuesWithoutPartialWrites()
    {
        await using var db = fixture.CreateContext();
        var category = new Category { Name = "Validation fixture" };
        var definition = new AttributeDefinition { Category = category, Name = "VRAM", DataType = AttributeDataType.Number };
        db.AttributeDefinitions.Add(definition); await db.SaveChangesAsync();
        try
        {
            foreach (var rows in new List<SpecificationInput>[]
            {
                [Row(definition, "12 GB")],
                [Row(definition, "12"), Row(definition, "13")],
                [new() { AttributeDefinitionId = int.MaxValue, Value = "forged" }]
            })
            {
                var controller = new AdminController(db);
                var input = new ProductInput { Name = "Invalid", Description = "Description", CategoryId = category.Id, Specifications = rows };
                Assert.IsType<ViewResult>(await controller.Create(input, null));
                Assert.False(controller.ModelState.IsValid);
                Assert.False(await db.Products.AnyAsync(p => p.CategoryId == category.Id));
            }
        }
        finally
        {
            await db.AttributeDefinitions.Where(d => d.Id == definition.Id).ExecuteDeleteAsync();
            await db.Categories.Where(c => c.Id == category.Id).ExecuteDeleteAsync();
        }
    }

    [PostgresFact]
    public async Task UsedBrandsDefinitionsAndCategoryAreProtectedWhileUnusedRecordsCanBeDeleted()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var brand = new Brand { Name = "Used brand" };
        var definition = new AttributeDefinition { CategoryId = 1, Name = "Used definition" };
        var product = Product(); product.Brand = brand; product.IsArchived = true;
        product.AttributeValues.Add(new() { AttributeDefinition = definition, TextValue = "value" });
        db.Products.Add(product); await db.SaveChangesAsync();
        Assert.IsType<ViewResult>(await new AdminController(db).DeleteBrand(brand.Id));
        Assert.IsType<ViewResult>(await new AdminController(db).DeleteAttributeDefinition(definition.Id));
        Assert.IsType<ViewResult>(await new AdminController(db).DeleteCategory(1));
        var unused = new Brand { Name = "Unused brand" }; db.Brands.Add(unused);
        var unusedDefinition = new AttributeDefinition { Name = "Unused definition", CategoryId = 1 };
        db.AttributeDefinitions.Add(unusedDefinition); await db.SaveChangesAsync();
        Assert.IsType<RedirectToActionResult>(await new AdminController(db).DeleteBrand(unused.Id));
        Assert.IsType<RedirectToActionResult>(await new AdminController(db).DeleteAttributeDefinition(unusedDefinition.Id));
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Brands\" WHERE \"Id\" = {brand.Id}"));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
    }

    [PostgresFact]
    public async Task UsedDefinitionCannotChangeTypeAndItsForeignKeyProtectsValues()
    {
        await using var db = fixture.CreateContext();
        var category = new Category { Name = "Used type fixture" };
        var definition = new AttributeDefinition { Category = category, Name = "VRAM", DataType = AttributeDataType.Number };
        var product = Product(); product.Category = category;
        product.AttributeValues.Add(new() { AttributeDefinition = definition, NumberValue = 12 });
        db.Products.Add(product); await db.SaveChangesAsync();
        try
        {
            var controller = new AdminController(db);
            Assert.IsType<ViewResult>(await controller.EditAttributeDefinition(definition.Id,
                new AttributeDefinitionInput { Name = "VRAM", DataType = AttributeDataType.Text }));
            Assert.False(controller.ModelState.IsValid);
            db.ChangeTracker.Clear();
            Assert.Equal(AttributeDataType.Number, (await db.AttributeDefinitions.FindAsync(definition.Id))!.DataType);
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM \"AttributeDefinitions\" WHERE \"Id\" = {definition.Id}"));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Products.Where(p => p.Id == product.Id).ExecuteDeleteAsync();
            await db.AttributeDefinitions.Where(d => d.Id == definition.Id).ExecuteDeleteAsync();
            await db.Categories.Where(c => c.Id == category.Id).ExecuteDeleteAsync();
        }
    }

    [PostgresFact]
    public async Task DuplicateValueAndMultipleTypedColumnsAreDatabaseProtected()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var definition = new AttributeDefinition { CategoryId = 1, Name = "Typed fixture" };
        var product = Product(); product.AttributeValues.Add(new() { AttributeDefinition = definition, TextValue = "first" });
        db.Products.Add(product); await db.SaveChangesAsync();
        var duplicate = new ProductAttributeValue { ProductId = product.Id, AttributeDefinitionId = definition.Id, TextValue = "duplicate" };
        db.ProductAttributeValues.Add(duplicate);
        var unique = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(unique.InnerException).SqlState);
        db.Entry(duplicate).State = EntityState.Detached;
        // EF's savepoint leaves the enclosing test transaction usable after the expected violation.
        db.ProductAttributeValues.Add(new() { ProductId = product.Id, AttributeDefinitionId = definition.Id, TextValue = "text", NumberValue = 1 });
        var check = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(check.InnerException).SqlState);
    }

    private static Product Product() => new() { Name = "Hardware fixture", Description = "Description", CategoryId = 1, Price = 100 };
    private static SpecificationInput Row(AttributeDefinition definition, string value) => new() { AttributeDefinitionId = definition.Id, Value = value };
}
