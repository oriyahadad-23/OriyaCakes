using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Hosting;
using OriyaCakes.Models;

namespace OriyaCakes.ViewModels
{
    // קובץ זה מרכז את מחלקות ה-ViewModel של הקטלוג, החיפוש, הסינון ודף פרטי המוצר בהתאם לעקרון ה-ViewModel ממעבדה 6
    public class ProductCardViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Specifications { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal? DiscountPrice { get; set; }
        public DateTime? DiscountEndDate { get; set; }
        public bool HasActiveDiscount { get; set; }
        public decimal EffectivePrice { get; set; }
        public int StockQuantity { get; set; }
        public string? Image { get; set; }
        public bool IsDairy { get; set; }
        public bool IsPareve { get; set; }
        public bool IsGlutenFree { get; set; }
        public int UnitsSold { get; set; }
    }

    public class CategoryFilterItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int ProductCount { get; set; }
    }

    // ViewModel מאוחד לדף הקטלוג: מחזיק גם את פרמטרי החיפוש/סינון/מיון מהטופס וגם את תוצאות המוצרים מהמסד
    public class ProductCatalogViewModel
    {
        [StringLength(100, ErrorMessage = "מונח החיפוש יכול להכיל עד 100 תווים.")]
        public string? SearchTerm { get; set; }

        public int? CategoryId { get; set; }

        [Range(0, 100000, ErrorMessage = "המחיר המינימלי חייב להיות 0 או יותר.")]
        public decimal? MinPrice { get; set; }

        [Range(0, 100000, ErrorMessage = "המחיר המקסימלי חייב להיות 0 או יותר.")]
        public decimal? MaxPrice { get; set; }

        public bool InStockOnly { get; set; }

        public bool OnSaleOnly { get; set; }

        public string? Kashrut { get; set; }

        public bool GlutenFreeOnly { get; set; }

        public string SortBy { get; set; } = "featured";

        public string? SelectedCategoryName { get; set; }

        public int TotalVisibleProductsCount { get; set; }

        public int FilteredProductsCount { get; set; }

        public List<CategoryFilterItemViewModel> Categories { get; set; } = new();

        public List<ProductCardViewModel> Products { get; set; } = new();
    }

    // ViewModel ייעודי לדף פרטי מוצר בודד כולל מוצרים דומים מאותה קטגוריה
    public class ProductDetailsViewModel
    {
        public ProductCardViewModel Product { get; set; } = new();
        public List<string> SpecificationLines { get; set; } = new();
        public List<ProductCardViewModel> RelatedProducts { get; set; } = new();
    }

    // פונקציות עזר משותפות לבניית כרטיס מוצר ואימות נתיבי תמונות מקומיות למניעת כפילות קוד בין הבקרים
    public static class ProductCatalogHelper
    {
        public static ProductCardViewModel ToCardViewModel(
            Product product,
            DateTime utcNow,
            int unitsSold,
            IWebHostEnvironment environment)
        {
            var isDiscountActive = product.IsDiscountActive(utcNow);
            var specs = product.Specifications ?? string.Empty;

            return new ProductCardViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Specifications = specs,
                CategoryId = product.CategoryId,
                CategoryName = product.Category?.Name ?? string.Empty,
                Price = product.Price,
                DiscountPrice = isDiscountActive ? product.DiscountPrice : null,
                DiscountEndDate = isDiscountActive ? product.DiscountEndDate : null,
                HasActiveDiscount = isDiscountActive,
                EffectivePrice = product.GetEffectivePrice(utcNow),
                StockQuantity = product.StockQuantity,
                Image = ResolveExistingImage(environment, product.Image),
                IsDairy = specs.Contains(Product.SpecKashrutDairy, StringComparison.Ordinal),
                IsPareve = specs.Contains(Product.SpecKashrutPareve, StringComparison.Ordinal),
                IsGlutenFree = specs.Contains(Product.SpecGlutenFreeYes, StringComparison.Ordinal),
                UnitsSold = unitsSold
            };
        }

        public static List<string> SplitSpecificationLines(string? specifications)
        {
            if (string.IsNullOrWhiteSpace(specifications))
            {
                return new List<string>();
            }

            return specifications
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();
        }

        // מאמת שנטענות רק תמונות מקומיות קיימות מתוך תיקיית wwwroot/images
        public static string? ResolveExistingImage(IWebHostEnvironment environment, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var path = value.Trim().Replace('\\', '/');
            if (path.StartsWith("~/"))
            {
                path = path.Substring(2);
            }

            path = path.TrimStart('/');
            if (!path.Contains('/'))
            {
                path = "images/" + path;
            }

            if (!path.StartsWith("images/", StringComparison.OrdinalIgnoreCase)
                || path.Contains("..")
                || path.Contains(':')
                || path.Contains('?')
                || path.Contains('#'))
            {
                return null;
            }

            return environment.WebRootFileProvider.GetFileInfo(path).Exists
                ? "~/" + path
                : null;
        }

        public static string GetOrderStatusLabel(OrderStatus status) => status switch
        {
            OrderStatus.Pending => "ממתינה לאישור (Pending)",
            OrderStatus.Processing => "בהכנה (Processing)",
            OrderStatus.Shipped => "נשלחה (Shipped)",
            OrderStatus.Delivered => "נמסרה (Delivered)",
            _ => status.ToString()
        };

        public static string GetPaymentStatusLabel(OrderPaymentStatus status) => status switch
        {
            OrderPaymentStatus.Succeeded => "שולם בהצלחה",
            OrderPaymentStatus.Failed => "תשלום נדחה",
            _ => status.ToString()
        };
    }

    // ViewModel עבור פריט בודד בסל הקניות
    public class CartItemViewModel
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string? Image { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal ActiveUnitPrice { get; set; }
        public decimal DiscountPerUnit { get; set; }
        public bool HasActiveDiscount { get; set; }
        public int Quantity { get; set; }
        public int StockQuantity { get; set; }
        public bool IsAvailable { get; set; }
        public string? AvailabilityNotice { get; set; }
        public decimal LineSubtotal { get; set; }
        public decimal LineDiscount { get; set; }
        public decimal LineTotal { get; set; }
    }

    // ViewModel לדף סל הקניות כולל סיכומי ביניים והנחות
    public class CartViewModel
    {
        public List<CartItemViewModel> Items { get; set; } = new();
        public int TotalQuantity { get; set; }
        public decimal SubtotalAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public bool HasUnavailableItems { get; set; }
    }

    // ViewModel לפריט בתצוגת Checkout
    public class CheckoutItemViewModel
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? Image { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountPerUnit { get; set; }
        public decimal FinalUnitPrice { get; set; }
        public int Quantity { get; set; }
        public decimal LineTotal { get; set; }
    }

    // ViewModel לדף התשלום המדומה (Checkout) כולל ולידציות קלט וטוקן למניעת הזמנה כפולה
    public class CheckoutViewModel
    {
        [Required]
        public string CheckoutToken { get; set; } = string.Empty;

        public int? BuyNowProductId { get; set; }

        public int? BuyNowQuantity { get; set; }

        [Required(ErrorMessage = "שם מקבל ההזמנה הוא שדה חובה.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "השם חייב להכיל בין 2 ל-100 תווים.")]
        public string CustomerName { get; set; } = string.Empty;

        [Required(ErrorMessage = "מספר טלפון הוא שדה חובה.")]
        [RegularExpression(@"^0\d{1,2}-?\d{7}$", ErrorMessage = "יש להזין מספר טלפון ישראלי תקין (למשל 0501234567).")]
        public string CustomerPhone { get; set; } = string.Empty;

        [Required(ErrorMessage = "כתובת למשלוח או ציון איסוף עצמי הם שדה חובה.")]
        [StringLength(300, MinimumLength = 4, ErrorMessage = "יש להזין כתובת מלאה או לציין איסוף עצמי.")]
        public string ShippingAddress { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "ההערות יכולות להכיל עד 500 תווים.")]
        public string? Notes { get; set; }

        [Required(ErrorMessage = "יש לבחור תוצאת סימולציית תשלום.")]
        public string SimulatedPaymentOutcome { get; set; } = "approve";

        public List<CheckoutItemViewModel> Items { get; set; } = new();
        public decimal SubtotalAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    // ViewModel להצגת שורה ברשימת "ההזמנות שלי"
    public class OrderSummaryViewModel
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public OrderStatus Status { get; set; }
        public OrderPaymentStatus PaymentStatus { get; set; }
        public decimal TotalAmount { get; set; }
        public int TotalUnits { get; set; }
    }

    // ViewModel לשורת מוצר בתוך דף פרטי הזמנה
    public class OrderItemDetailsViewModel
    {
        public int ProductId { get; set; }
        public string ProductNameSnapshot { get; set; } = string.Empty;
        public decimal UnitPriceSnapshot { get; set; }
        public decimal DiscountPerUnitSnapshot { get; set; }
        public decimal FinalUnitPriceSnapshot { get; set; }
        public int Quantity { get; set; }
        public decimal LineTotal { get; set; }
    }

    // ViewModel לדף פרטי הזמנה בודדת של לקוח
    public class OrderDetailsViewModel
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? PaidAt { get; set; }
        public OrderStatus Status { get; set; }
        public OrderPaymentStatus PaymentStatus { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string ShippingAddress { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public decimal SubtotalAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public List<OrderItemDetailsViewModel> Items { get; set; } = new();
    }
}
