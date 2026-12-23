using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OriyaCakes.Models
{
    // מייצג מוצר בקונדיטוריה כולל מלאי, מפרט מובנה, הסתרה/מחיקה לוגית ומנגנון מבצע מוגבל בזמן
    public class Product : IValidatableObject
    {
        public const string SpecKashrutPrefix = "כשרות:";
        public const string SpecKashrutDairy = "כשרות: חלבי";
        public const string SpecKashrutPareve = "כשרות: פרווה";
        public const string SpecGlutenFreePrefix = "ללא גלוטן:";
        public const string SpecGlutenFreeYes = "ללא גלוטן: כן";
        public const string SpecGlutenFreeNo = "ללא גלוטן: לא";

        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "שם המוצר הוא שדה חובה.")]
        [StringLength(200, ErrorMessage = "שם המוצר יכול להכיל עד 200 תווים.")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "תיאור המוצר הוא שדה חובה.")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "נתיב תמונת המוצר הוא שדה חובה.")]
        public string Image { get; set; } = string.Empty;

        [Range(0.01, double.MaxValue, ErrorMessage = "המחיר חייב להיות גדול מ-0.")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "המלאי לא יכול להיות שלילי.")]
        public int StockQuantity { get; set; }

        [Required(ErrorMessage = "מפרט המוצר הוא שדה חובה.")]
        public string Specifications { get; set; } = string.Empty;

        public int CategoryId { get; set; }

        public Category Category { get; set; } = null!;

        // הסתרה זמנית מהקטלוג ומהמלצות ה-AI (ניתן להחזיר לתצוגה)
        public bool IsHidden { get; set; } = false;

        // הסרה לוגית של מוצר מהחנות תוך שמירה על היסטוריית ההזמנות במסד הנתונים
        public bool IsDeleted { get; set; } = false;

        [Column(TypeName = "decimal(18,2)")]
        public decimal? DiscountPrice { get; set; }

        public DateTime? DiscountStartDate { get; set; }

        public DateTime? DiscountEndDate { get; set; }

        public ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();

        public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

        // האם המוצר מותר להצגה בקטלוג ובהמלצות ה-AI
        [NotMapped]
        public bool IsVisibleInCatalog => !IsHidden && !IsDeleted;

        // בדיקה האם למבצע יש הגדרה מלאה והוא פעיל כרגע (לפי זמן UTC)
        public bool IsDiscountActive(DateTime? utcNow = null)
        {
            if (!DiscountPrice.HasValue || !DiscountStartDate.HasValue || !DiscountEndDate.HasValue)
            {
                return false;
            }

            if (DiscountPrice.Value <= 0 || DiscountPrice.Value >= Price)
            {
                return false;
            }

            if (DiscountEndDate.Value <= DiscountStartDate.Value ||
                DiscountEndDate.Value > DiscountStartDate.Value.AddDays(7))
            {
                return false;
            }

            var now = utcNow ?? DateTime.UtcNow;
            return now >= DiscountStartDate.Value && now <= DiscountEndDate.Value;
        }

        // החזרת המחיר לתשלום בפועל (מחיר מבצע רק כשהמבצע פעיל, אחרת המחיר הרגיל)
        public decimal GetEffectivePrice(DateTime? utcNow = null)
        {
            return IsDiscountActive(utcNow) ? DiscountPrice!.Value : Price;
        }

        // בניית מחרוזת מפרט בפורמט אחיד עבור סינון אמין ועוזר ה-AI
        public static string FormatSpecifications(bool isDairy, bool isGlutenFree, string? additionalDetails = null)
        {
            var lines = new List<string>
            {
                isDairy ? SpecKashrutDairy : SpecKashrutPareve,
                isGlutenFree ? SpecGlutenFreeYes : SpecGlutenFreeNo
            };

            if (!string.IsNullOrWhiteSpace(additionalDetails))
            {
                foreach (var rawLine in additionalDetails.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = rawLine.Trim();
                    if (string.IsNullOrWhiteSpace(trimmed))
                    {
                        continue;
                    }

                    if (trimmed.StartsWith(SpecKashrutPrefix, StringComparison.OrdinalIgnoreCase) ||
                        trimmed.StartsWith(SpecGlutenFreePrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    lines.Add(trimmed);
                }
            }

            return string.Join(Environment.NewLine, lines);
        }

        // ולידציית צד שרת לכללי המבצע והמפרט המובנה
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var hasPrice = DiscountPrice.HasValue;
            var hasStart = DiscountStartDate.HasValue;
            var hasEnd = DiscountEndDate.HasValue;

            if (hasPrice || hasStart || hasEnd)
            {
                if (!hasPrice || !hasStart || !hasEnd)
                {
                    yield return new ValidationResult(
                        "יש להגדיר את כל שדות המבצע יחד (מחיר מבצע, תאריך התחלה ותאריך סיום) או להשאיר את כולם ריקים.",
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

                    if (DiscountPrice.Value >= Price)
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

            if (!string.IsNullOrWhiteSpace(Specifications))
            {
                var hasKashrut = Specifications.Contains(SpecKashrutDairy, StringComparison.Ordinal) ||
                                 Specifications.Contains(SpecKashrutPareve, StringComparison.Ordinal);
                var hasGluten = Specifications.Contains(SpecGlutenFreeYes, StringComparison.Ordinal) ||
                                Specifications.Contains(SpecGlutenFreeNo, StringComparison.Ordinal);

                if (!hasKashrut || !hasGluten)
                {
                    yield return new ValidationResult(
                        "המפרט חייב לכלול את הפורמט האחיד לכשרות (חלבי/פרווה) ולגלוטן.",
                        new[] { nameof(Specifications) });
                }
            }
        }
    }
}