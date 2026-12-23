using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace OriyaCakes.Models
{
    // סטטוסי ההזמנה כנדרש בדרישות הפרויקט לניהול ועדכון על ידי המנהלת
    public enum OrderStatus
    {
        Pending = 0,
        Processing = 1,
        Shipped = 2,
        Delivered = 3
    }

    // סטטוס התשלום המדומה לצורך זיהוי הזמנות ששולמו בהצלחה (לחישוב פופולריות ומעקב)
    public enum OrderPaymentStatus
    {
        Succeeded = 1,
        Failed = 2
    }

    // קובץ זה מייצג הזמנה של לקוח לאחר תשלום מדומה, כולל מזהה ייחודי למניעת הזמנה כפולה ופרטי משלוח
    public class Order
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        public IdentityUser User { get; set; } = null!;

        // מזהה Checkout ייחודי למניעת יצירת הזמנה כפולה בלחיצה כפולה או רענון דף
        [Required]
        [StringLength(64)]
        public string CheckoutToken { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public OrderStatus Status { get; set; } = OrderStatus.Pending;

        public OrderPaymentStatus PaymentStatus { get; set; } = OrderPaymentStatus.Succeeded;

        public DateTime? PaidAt { get; set; }

        [Range(0, double.MaxValue)]
        [Column(TypeName = "decimal(18,2)")]
        public decimal SubtotalAmount { get; set; }

        [Range(0, double.MaxValue)]
        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; }

        [Range(0.01, double.MaxValue)]
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        [Required(ErrorMessage = "שם מקבל ההזמנה הוא שדה חובה.")]
        [StringLength(100, ErrorMessage = "שם מקבל ההזמנה יכול להכיל עד 100 תווים.")]
        public string CustomerName { get; set; } = string.Empty;

        [Required(ErrorMessage = "מספר טלפון הוא שדה חובה.")]
        [StringLength(20, ErrorMessage = "מספר הטלפון יכול להכיל עד 20 תווים.")]
        public string CustomerPhone { get; set; } = string.Empty;

        [Required(ErrorMessage = "כתובת למשלוח או ציון איסוף עצמי הם שדה חובה.")]
        [StringLength(300, ErrorMessage = "הכתובת יכולה להכיל עד 300 תווים.")]
        public string ShippingAddress { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "ההערות יכולות להכיל עד 500 תווים.")]
        public string? Notes { get; set; }

        public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    }
}
