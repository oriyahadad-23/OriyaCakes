using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OriyaCakes.Models;

namespace OriyaCakes.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Product> Products { get; set; }

        public DbSet<Category> Categories { get; set; }

        public DbSet<Cart> Carts { get; set; }

        public DbSet<CartItem> CartItems { get; set; }

        public DbSet<Order> Orders { get; set; }

        public DbSet<OrderItem> OrderItems { get; set; }

        //הגדרת מבנה מסד הנתונים 
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Category>().HasData(
                new Category
                {
                    Id = 1,
                    Name = "עוגות מעוצבות"
                },
                new Category
                {
                    Id = 2,
                    Name = "עוגות מוס"
                },
                new Category
                {
                    Id = 3,
                    Name = "מארזי קינוחים"
                },
                new Category
                {
                    Id = 4,
                    Name = " עוגות ועוגיות - לכבוד שבת קודש"
                }
            );
            //הגדרת אילוצים ברמת מסד נתונים - למשל שמלאי לא יהיה שלילי
            modelBuilder.Entity<Product>().ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_Product_Stock",
                    "StockQuantity >= 0");

                t.HasCheckConstraint(
                    "CK_Product_Price",
                    "Price > 0");

                // אילוץ תקינות למבצע: כל השדות יחד או ריקים יחד, מחיר מבצע תקף, וטווח של עד 7 ימים
                t.HasCheckConstraint(
                    "CK_Product_Discount",
                    "(DiscountPrice IS NULL AND DiscountStartDate IS NULL AND DiscountEndDate IS NULL) OR (DiscountPrice IS NOT NULL AND DiscountStartDate IS NOT NULL AND DiscountEndDate IS NOT NULL AND DiscountPrice > 0 AND DiscountPrice < Price AND DiscountEndDate > DiscountStartDate AND DiscountEndDate <= DATEADD(DAY, 7, DiscountStartDate))");
            });

            modelBuilder.Entity<Cart>(entity =>
            {
                entity.HasIndex(c => c.UserId).IsUnique();

                entity.HasOne(c => c.User)
                    .WithMany()
                    .HasForeignKey(c => c.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<CartItem>(entity =>
            {
                entity.ToTable(t =>
                    t.HasCheckConstraint("CK_CartItem_Quantity", "Quantity > 0"));

                entity.HasIndex(ci => new { ci.CartId, ci.ProductId }).IsUnique();

                entity.HasOne(ci => ci.Cart)
                    .WithMany(c => c.Items)
                    .HasForeignKey(ci => ci.CartId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(ci => ci.Product)
                    .WithMany(p => p.CartItems)
                    .HasForeignKey(ci => ci.ProductId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Order>(entity =>
            {
                entity.ToTable(t =>
                    t.HasCheckConstraint(
                        "CK_Order_Amounts",
                        "SubtotalAmount >= 0 AND DiscountAmount >= 0 AND TotalAmount > 0"));

                entity.HasIndex(o => o.CheckoutToken).IsUnique();
                entity.HasIndex(o => new { o.UserId, o.CreatedAt });

                entity.HasOne(o => o.User)
                    .WithMany()
                    .HasForeignKey(o => o.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<OrderItem>(entity =>
            {
                entity.ToTable(t =>
                    t.HasCheckConstraint(
                        "CK_OrderItem_Values",
                        "Quantity > 0 AND UnitPriceSnapshot > 0 AND DiscountPerUnitSnapshot >= 0 AND FinalUnitPriceSnapshot > 0 AND LineTotal > 0"));

                entity.HasOne(oi => oi.Order)
                    .WithMany(o => o.Items)
                    .HasForeignKey(oi => oi.OrderId)
                    .OnDelete(DeleteBehavior.Cascade);

                // מניעת מחיקה פיזית של מוצר שקיים בהיסטוריית הזמנות
                entity.HasOne(oi => oi.Product)
                    .WithMany(p => p.OrderItems)
                    .HasForeignKey(oi => oi.ProductId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}