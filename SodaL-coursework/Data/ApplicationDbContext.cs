using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Models;

namespace SodaL_coursework.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Product> Products { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Brand> Brands { get; set; }
        public DbSet<AttributeDefinition> AttributeDefinitions { get; set; }
        public DbSet<ProductAttributeValue> ProductAttributeValues { get; set; }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            NormalizeCatalog();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            NormalizeCatalog();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private void NormalizeCatalog()
        {
            foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
            {
                switch (entry.Entity)
                {
                    case Brand brand: brand.Name = brand.Name.Trim(); break;
                    case Product product: product.SKU = Services.CatalogSpecifications.OptionalText(product.SKU); break;
                    case AttributeDefinition definition:
                        definition.Name = definition.Name.Trim();
                        definition.Unit = Services.CatalogSpecifications.OptionalText(definition.Unit);
                        break;
                }
            }
        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            // Preserve the applied Identity key column lengths; avoid unrelated schema churn.
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<string>>().Property(u => u.LoginProvider).HasMaxLength(128);
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<string>>().Property(u => u.ProviderKey).HasMaxLength(128);
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<string>>().Property(u => u.LoginProvider).HasMaxLength(128);
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<string>>().Property(u => u.Name).HasMaxLength(128);
            builder.Entity<Product>(entity =>
            {
                entity.Property(p => p.SKU).HasMaxLength(64);
                entity.Property<string>("NormalizedSKU").HasComputedColumnSql("lower(btrim(\"SKU\"))", stored: true);
                entity.HasIndex("NormalizedSKU").IsUnique();
                entity.HasOne(p => p.Brand).WithMany(b => b.Products)
                    .HasForeignKey(p => p.BrandId).OnDelete(DeleteBehavior.Restrict);
                entity.Property(p => p.Price).HasPrecision(18, 2);
                entity.HasOne(p => p.Category).WithMany(c => c.Products)
                    .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
                entity.ToTable(table =>
                {
                    table.HasCheckConstraint("CK_Products_Price", "\"Price\" >= 0");
                    table.HasCheckConstraint("CK_Products_Discount", "\"DiscountPercent\" BETWEEN 0 AND 100");
                    table.HasCheckConstraint("CK_Products_SKU", "\"SKU\" IS NULL OR (\"SKU\" = btrim(\"SKU\") AND length(\"SKU\") > 0)");
                });
            });
            builder.Entity<Brand>(entity =>
            {
                entity.Property(b => b.Name).HasMaxLength(100).IsRequired();
                entity.Property<string>("NormalizedName").HasComputedColumnSql("lower(btrim(\"Name\"))", stored: true);
                entity.HasIndex("NormalizedName").IsUnique();
                entity.ToTable(t => t.HasCheckConstraint("CK_Brands_Name", "\"Name\" = btrim(\"Name\") AND length(\"Name\") > 0"));
            });
            builder.Entity<AttributeDefinition>(entity =>
            {
                entity.Property(d => d.Name).HasMaxLength(100).IsRequired();
                entity.Property(d => d.Unit).HasMaxLength(30);
                entity.Property<string>("NormalizedName").HasComputedColumnSql("lower(btrim(\"Name\"))", stored: true);
                entity.HasIndex("CategoryId", "NormalizedName").IsUnique();
                entity.HasOne(d => d.Category).WithMany().HasForeignKey(d => d.CategoryId).OnDelete(DeleteBehavior.Restrict);
                entity.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_AttributeDefinitions_Name", "\"Name\" = btrim(\"Name\") AND length(\"Name\") > 0");
                    t.HasCheckConstraint("CK_AttributeDefinitions_DataType", "\"DataType\" IN (0, 1, 2)");
                    t.HasCheckConstraint("CK_AttributeDefinitions_SortOrder", "\"SortOrder\" >= 0");
                    t.HasCheckConstraint("CK_AttributeDefinitions_Unit", "\"Unit\" IS NULL OR (\"Unit\" = btrim(\"Unit\") AND length(\"Unit\") > 0)");
                });
            });
            builder.Entity<ProductAttributeValue>(entity =>
            {
                entity.Property(v => v.TextValue).HasMaxLength(2000);
                // Unconstrained PostgreSQL numeric avoids silently rounding technical measurements.
                entity.Property(v => v.NumberValue).HasColumnType("numeric");
                entity.HasIndex(v => new { v.ProductId, v.AttributeDefinitionId }).IsUnique();
                entity.HasOne(v => v.Product).WithMany(p => p.AttributeValues).HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(v => v.AttributeDefinition).WithMany(d => d.Values).HasForeignKey(v => v.AttributeDefinitionId).OnDelete(DeleteBehavior.Restrict);
                entity.ToTable(t => t.HasCheckConstraint("CK_ProductAttributeValues_OneValue",
                    "num_nonnulls(\"TextValue\", \"NumberValue\", \"BooleanValue\") = 1 AND (\"TextValue\" IS NULL OR length(btrim(\"TextValue\")) > 0)"));
            });
            builder.Entity<OrderItem>(entity =>
            {
                entity.Property(i => i.PriceAtTimeOfOrder).HasPrecision(18, 2);
                entity.Property(i => i.ProductNameSnapshot).IsRequired();
                entity.Ignore(i => i.LineTotal);
                entity.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
                entity.ToTable(table =>
                {
                    table.HasCheckConstraint("CK_OrderItems_Quantity", "\"Quantity\" > 0");
                    table.HasCheckConstraint("CK_OrderItems_Price", "\"PriceAtTimeOfOrder\" >= 0");
                });
            });
            builder.Entity<Order>(entity =>
            {
                entity.Property(o => o.TotalAmount).HasPrecision(18, 2);
                entity.Property(o => o.CheckoutToken).HasMaxLength(64);
                entity.HasIndex(o => o.CheckoutToken).IsUnique();
                entity.Property(o => o.Status).IsConcurrencyToken();
                entity.HasOne(o => o.User).WithMany().HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Restrict);
                entity.ToTable(table =>
                {
                    table.HasCheckConstraint("CK_Orders_Total", "\"TotalAmount\" >= 0");
                    table.HasCheckConstraint("CK_Orders_Status", "\"Status\" IN ('New', 'Processing', 'Completed', 'Cancelled')");
                });
            });
        }
    }
}
