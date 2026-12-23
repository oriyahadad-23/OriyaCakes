using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OriyaCakes.Data;
using OriyaCakes.Services;
using OriyaCakes.ViewModels;

namespace OriyaCakes.Controllers
{
    // קובץ זה מטפל בבקשות הצ'אט של עוזר הקניות AI ב-JSON, שולח מוצרים גלויים מהמסד לשירות ה-AI, ומאמת כל מזהה מוצר מול OriyaCakesDB
    [AllowAnonymous]
    public class AiAssistantController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IAiShoppingService _aiShoppingService;
        private readonly IWebHostEnvironment _environment;

        public AiAssistantController(
            ApplicationDbContext context,
            IAiShoppingService aiShoppingService,
            IWebHostEnvironment environment)
        {
            _context = context;
            _aiShoppingService = aiShoppingService;
            _environment = environment;
        }

        [HttpPost]
        [Route("AiAssistant/Ask")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ask([FromBody] AiChatRequestViewModel? request)
        {
            if (request == null || !ModelState.IsValid)
            {
                var validationError = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault() ?? "יש להזין שאלה תקינה.";

                return BadRequest(new AiChatResponseViewModel
                {
                    Success = false,
                    IsProviderConfigured = true,
                    ErrorMessage = validationError
                });
            }

            var now = DateTime.UtcNow;

            var visibleProducts = await _context.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Where(p => !p.IsHidden && !p.IsDeleted)
                .OrderBy(p => p.Id)
                .ToListAsync(HttpContext.RequestAborted);

            var snapshots = visibleProducts.Select(p => new AiCatalogProductSnapshot
            {
                Id = p.Id,
                Name = p.Name,
                CategoryName = p.Category?.Name ?? string.Empty,
                Price = p.Price,
                EffectivePrice = p.GetEffectivePrice(now),
                HasActiveDiscount = p.IsDiscountActive(now),
                StockQuantity = p.StockQuantity,
                Description = p.Description,
                Specifications = p.Specifications
            }).ToList();

            var aiResult = await _aiShoppingService.AskAsync(
                request.Question.Trim(),
                snapshots,
                HttpContext.RequestAborted);

            if (!aiResult.IsConfigured)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new AiChatResponseViewModel
                {
                    Success = false,
                    IsProviderConfigured = false,
                    ErrorMessage = aiResult.ErrorMessage
                });
            }

            if (!aiResult.Success)
            {
                return StatusCode(StatusCodes.Status502BadGateway, new AiChatResponseViewModel
                {
                    Success = false,
                    IsProviderConfigured = true,
                    ErrorMessage = aiResult.ErrorMessage ?? "שירות ה-AI אינו זמין כרגע. ניתן להמשיך לגלוש ולרכוש בחנות כרגיל."
                });
            }

            // אימות מזהי המוצרים שהוחזרו מה-AI ישירות מול מסד הנתונים והצגת נתונים מאומתים בלבד (עד 3 מוצרים במלאי)
            var candidateIds = aiResult.RecommendedProductIds
                .Distinct()
                .Take(3)
                .ToList();

            var verifiedProducts = new List<AiRecommendedProductViewModel>();
            if (candidateIds.Count > 0)
            {
                var dbMatched = await _context.Products
                    .AsNoTracking()
                    .Include(p => p.Category)
                    .Where(p => candidateIds.Contains(p.Id) && !p.IsHidden && !p.IsDeleted && p.StockQuantity > 0)
                    .ToDictionaryAsync(p => p.Id, HttpContext.RequestAborted);

                foreach (var id in candidateIds)
                {
                    if (!dbMatched.TryGetValue(id, out var product))
                    {
                        continue;
                    }

                    var resolvedImage = ProductCatalogHelper.ResolveExistingImage(_environment, product.Image);

                    verifiedProducts.Add(new AiRecommendedProductViewModel
                    {
                        Id = product.Id,
                        Name = product.Name,
                        CategoryName = product.Category?.Name ?? string.Empty,
                        Price = product.Price,
                        DiscountPrice = product.IsDiscountActive(now) ? product.DiscountPrice : null,
                        HasActiveDiscount = product.IsDiscountActive(now),
                        EffectivePrice = product.GetEffectivePrice(now),
                        StockQuantity = product.StockQuantity,
                        Specifications = product.Specifications,
                        Image = resolvedImage != null ? Url.Content(resolvedImage) : null
                    });
                }
            }

            var answerText = aiResult.ReplyText;
            if (candidateIds.Count > 0 && verifiedProducts.Count == 0)
            {
                answerText = "לא נמצאו מוצרים מתאימים וזמינים במלאי עבור הבקשה שלך.";
            }

            return Ok(new AiChatResponseViewModel
            {
                Success = true,
                IsProviderConfigured = true,
                Answer = answerText,
                RecommendedProducts = verifiedProducts
            });
        }
    }
}
