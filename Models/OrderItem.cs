using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OriyaCakes.Models
{
    // קובץ זה מייצג שורה בהזמנה ושומר צילום מצב (Snapshot) של שם המוצר, המחיר, ההנחה והכמות בעת הרכישה
    public class OrderItem
    {
        [Key]
        public int Id { get; set; }

        public int OrderId { get; set; }

        public Order Order { get; set; } = null!;

        public int ProductId { get; set; }

        public Product Product { get; set; } = null!;

        // צילום מצב של שם המוצר בעת הרכישה כדי שהיסטוריית ההזמנות תישמר גם אם המוצר יוסר או ישונה בעתיד
        [Required]
        [StringLength(200)]
        public string ProductNameSnapshot { get; set; } = string.Empty;

        [Range(0.01, double.MaxValue)]
        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitPriceSnapshot { get; set; }

        [Range(0, double.MaxValue)]
        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountPerUnitSnapshot { get; set; }

        [Range(0.01, double.MaxValue)]
        [Column(TypeName = "decimal(18,2)")]
        public decimal FinalUnitPriceSnapshot { get; set; }

        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }

        [Range(0.01, double.MaxValue)]
        [Column(TypeName = "decimal(18,2)")]
        public decimal LineTotal { get; set; }
    }
}
