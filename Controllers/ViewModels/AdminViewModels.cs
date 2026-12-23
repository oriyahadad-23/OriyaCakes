using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using OriyaCakes.Models;

namespace OriyaCakes.ViewModels
{
    // קובץ זה מרכז את מחלקות ה-ViewModel של פאנל הניהול (מוצרים, מבצעים, קטגוריות, הזמנות ולקוחות) כולל ולידציות צד שרת לפי מעבדות 4+5 ו-6
    public class AdminDashboardStatsViewModel
    {
        public int ActiveProductsCount { get; set; }
        public int HiddenProductsCount { get; set; }
        public int OutOfStockCount { get; set; }
        public int ActiveDiscountsCount { get; set; }
        public int PendingOrdersCount { get; set; }
    }

    public class AdminProductRowViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string? Image { get; set; }
        public decimal Price { get; set; }
        public decimal? DiscountPrice { get; set; }
        public bool HasActiveDiscount { get; set; }
        public DateTime? DiscountStartDate { get; set; }
        public DateTime? DiscountEndDate { get; set; }
        public int StockQuantity { get; set; }
        public bool IsHidden { get; set; }
        public bool IsDairy { get; set; }
        public bool IsGlutenFree { get; set; }
    }

    public class AdminProductsIndexViewModel
    {
        public string? SearchTerm { get; set; }
        public int? CategoryId { get; set; }
        public string? VisibilityFilter { get; set; }
        public AdminDashboardStatsViewModel Stats { get; set; } = new();
        public List<SelectListItem> Categories { get; set; } = new();
        public List<AdminProductRowViewModel> Products { get; set; } = new();
    }

    // טופס משותף ליצירה ועריכה של מוצר כולל הפורמט האחיד של המפרט והגדרת מבצע עד 7 ימים
    public class AdminProductFormViewModel : IValidatableObject
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "שם המוצר הוא שדה חובה.")]
        [StringLength(200, MinimumLength = 2, ErrorMessage = "שם המוצר חייב להכיל בין 2 ל-200 תווים.")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "תיאור המוצר הוא שדה חובה.")]
        [StringLength(2000, MinimumLength = 5, ErrorMessage = "תיאור המוצר חייב להכיל לפחות 5 תווים.")]
        public string Description { get; set; } = string.Empty;

        public string? Image { get; set; }

        public IFormFile? ImageFile { get; set; }

        [Required(ErrorMessage = "יש לבחור קטגוריה.")]
        [Range(1, int.MaxValue, ErrorMessage = "יש לבחור קטגוריה תקינה.")]
        public int CategoryId { get; set; }

        [Required(ErrorMessage = "מחיר המוצר הוא שדה חובה.")]
        [Range(0.01, 100000, ErrorMessage = "המחיר חייב להיות גדול מ-0.")]
        public decimal Price { get; set; }

        [Required(ErrorMessage = "כמות המלאי היא שדה חובה.")]
        [Range(0, 100000, ErrorMessage = "כמות המלאי אינה יכולה להיות שלילית.")]
        public int StockQuantity { get; set; }

        public bool IsHidden { get; set; }

        public bool IsDairy { get; set; } = true;

        public bool IsGlutenFree { get; set; }

        [StringLength(1500, ErrorMessage = "פירוט המפרט הנוסף יכול להכיל עד 1500 תווים.")]
        public string? AdditionalSpecifications { get; set; }

        public decimal? DiscountPrice { get; set; }

        [DataType(DataType.DateTime)]
        public DateTime? DiscountStartDate { get; set; }

        [DataType(DataType.DateTime)]
        public DateTime? DiscountEndDate { get; set; }

        public List<SelectListItem> Categories { get; set; } = new();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (ImageFile == null && string.IsNullOrWhiteSpace(Image))
            {
                yield return new ValidationResult(
                    "יש להעלות תמונת מוצר או לציין נתיב תמונה קיים בתיקיית images.",
                    new[] { nameof(Image) });
            }

            if (ImageFile != null)
            {
                var ext = Path.GetExtension(ImageFile.FileName).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".webp")
                {
                    yield return new ValidationResult(
                        "ניתן להעלות רק קבצי תמונה מסוג PNG, JPG, JPEG או WEBP.",
                        new[] { nameof(ImageFile) });
                }

                if (ImageFile.Length > 5 * 1024 * 1024)
                {
                    yield return new ValidationResult(
                        "גודל קובץ התמונה אינו יכול לעלות על 5MB.",
                        new[] { nameof(ImageFile) });
                }
            }

            var hasDiscountPrice = DiscountPrice.HasValue;
            var hasStart = DiscountStartDate.HasValue;
            var hasEnd = DiscountEndDate.HasValue;

            if (hasDiscountPrice || hasStart || hasEnd)
            {
                if (!hasDiscountPrice || !hasStart || !hasEnd)
                {
                    yield return new ValidationResult(
                        "כדי להגדיר מבצע יש למלא יחד מחיר מבצע, תאריך התחלה ותאריך סיום (או להשאיר את כולם ריקים).",
                        new[] { nameof(DiscountPrice), nameof(DiscountStartDate), nameof(DiscountEndDate) });
                }
                else
                {
                    if (DiscountPrice!.Value <= 0)
                    {
                        yield return new ValidationResult(
                            "מחיר המבצע חייב להיות חיובי.",
                            new[] { nameof(DiscountPrice) });
                    }
                    else if (DiscountPrice.Value >= Price)
                    {
                        yield return new ValidationResult(
                            "מחיר המבצע חייב להיות נמוך מהמחיר המקורי.",
                            new[] { nameof(DiscountPrice) });
                    }

                    if (DiscountEndDate!.Value <= DiscountStartDate!.Value)
                    {
                        yield return new ValidationResult(
                            "תאריך סיום המבצע חייב להיות מאוחר מתאריך ההתחלה.",
                            new[] { nameof(DiscountEndDate) });
                    }
                    else if (DiscountEndDate.Value > DiscountStartDate.Value.AddDays(7))
                    {
                        yield return new ValidationResult(
                            "משך המבצע המקסימלי הוא 7 ימים בלבד.",
                            new[] { nameof(DiscountEndDate) });
                    }
                }
            }
        }
    }

    public class AdminCategoryItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int ActiveProductCount { get; set; }
        public int TotalProductCount { get; set; }
    }

    public class AdminCategoriesViewModel
    {
        [Required(ErrorMessage = "שם הקטגוריה הוא שדה חובה.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "שם הקטגוריה חייב להכיל בין 2 ל-100 תווים.")]
        public string NewCategoryName { get; set; } = string.Empty;

        public List<AdminCategoryItemViewModel> Categories { get; set; } = new();
    }

    public class AdminOrderRowViewModel
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string CustomerEmail { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public OrderStatus Status { get; set; }
        public OrderPaymentStatus PaymentStatus { get; set; }
        public decimal TotalAmount { get; set; }
        public int TotalUnits { get; set; }
    }

    public class AdminOrdersViewModel
    {
        public OrderStatus? StatusFilter { get; set; }
        public string? UserIdFilter { get; set; }
        public string? FilteredCustomerEmail { get; set; }
        public List<AdminOrderRowViewModel> Orders { get; set; } = new();
    }

    public class AdminCustomerRowViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string RolesDisplay { get; set; } = string.Empty;
        public int OrdersCount { get; set; }
        public decimal TotalSpent { get; set; }
        public DateTime? LastOrderDate { get; set; }
    }
}
