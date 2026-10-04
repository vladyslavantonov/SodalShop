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
                entity.Property(p => p.Price).HasPrecision(18, 2);
                entity.HasOne(p => p.Category).WithMany(c => c.Products)
                    .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
                entity.ToTable(table =>
                {
                    table.HasCheckConstraint("CK_Products_Price", "\"Price\" >= 0");
                    table.HasCheckConstraint("CK_Products_Discount", "\"DiscountPercent\" BETWEEN 0 AND 100");
                });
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
