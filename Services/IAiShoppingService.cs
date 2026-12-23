namespace OriyaCakes.Services
{
    // קובץ זה מגדיר את ממשק התקשורת מול ספק ה-AI החיצוני בצד השרת ואת מימוש ברירת המחדל לפני חיבור ספק חיצוני
    public class AiCatalogProductSnapshot
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal EffectivePrice { get; set; }
        public bool HasActiveDiscount { get; set; }
        public int StockQuantity { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Specifications { get; set; } = string.Empty;
    }

    public class AiProviderResult
    {
        public bool Success { get; set; }
        public bool IsConfigured { get; set; }
        public string ReplyText { get; set; } = string.Empty;
        public List<int> RecommendedProductIds { get; set; } = new();
        public string? ErrorMessage { get; set; }
    }

    public interface IAiShoppingService
    {
        Task<AiProviderResult> AskAsync(
            string question,
            IReadOnlyList<AiCatalogProductSnapshot> catalogProducts,
            CancellationToken cancellationToken = default);
    }

    // מימוש זמני נקי עד לחיבור מפתח וספק AI חיצוני (אינו ממציא מוצרים ומחזיר חיווי ברור ללא שיבוש פעולת החנות)
    public class UnconfiguredAiShoppingService : IAiShoppingService
    {
        public Task<AiProviderResult> AskAsync(
            string question,
            IReadOnlyList<AiCatalogProductSnapshot> catalogProducts,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new AiProviderResult
            {
                Success = false,
                IsConfigured = false,
                ErrorMessage = "עוזר ה-AI החיצוני עדיין לא חובר לספק. הממשק, בקר ה-JSON ואימות המוצרים מול מסד הנתונים כבר מוכנים לחיבור."
            });
        }
    }
}
