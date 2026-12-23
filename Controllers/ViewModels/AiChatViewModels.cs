using System.ComponentModel.DataAnnotations;

namespace OriyaCakes.ViewModels
{
    // קובץ זה מגדיר את מבני הנתונים (ViewModels) לבקשת JSON ולתשובת JSON של עוזר הקניות AI בצד השרת והלקוח
    public class AiChatRequestViewModel
    {
        [Required(ErrorMessage = "יש להזין שאלה לפני השליחה.")]
        [StringLength(500, MinimumLength = 2, ErrorMessage = "השאלה חייבת להכיל בין 2 ל-500 תווים.")]
        public string Question { get; set; } = string.Empty;
    }

    // פרטי מוצר מאומתים מתוך מסד הנתונים בלבד (לעולם לא ערכים שהומצאו על ידי ה-AI)
    public class AiRecommendedProductViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal? DiscountPrice { get; set; }
        public bool HasActiveDiscount { get; set; }
        public decimal EffectivePrice { get; set; }
        public int StockQuantity { get; set; }
        public string Specifications { get; set; } = string.Empty;
        public string? Image { get; set; }
    }

    public class AiChatResponseViewModel
    {
        public bool Success { get; set; }
        public bool IsProviderConfigured { get; set; }
        public string Answer { get; set; } = string.Empty;
        public string? ErrorMessage { get; set; }
        public List<AiRecommendedProductViewModel> RecommendedProducts { get; set; } = new();
    }
}
