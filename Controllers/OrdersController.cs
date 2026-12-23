using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OriyaCakes.Data;
using OriyaCakes.Models;
using OriyaCakes.Services;
using OriyaCakes.ViewModels;

namespace OriyaCakes.Controllers
{
    // קובץ זה מנהל רכישה (Checkout ו-Buy Now), תשלום מדומה עם טרנזקציה אטומית ומניעת כפילות, וצפיית לקוח בהזמנות שלו בלבד
    [Authorize]
    public class OrdersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly CartService _cartService;
        private readonly IWebHostEnvironment _environment;

        public OrdersController(
            ApplicationDbContext context,
            CartService cartService,
            IWebHostEnvironment environment)
        {
            _context = context;
            _cartService = cartService;
            _environment = environment;
        }

        [HttpGet]
        public async Task<IActionResult> Checkout(int? productId = null, int? quantity = null)
        {
            var userId = CartService.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            await _cartService.MergeGuestCartIfNeededAsync(userId);

            var model = new CheckoutViewModel
            {
                CheckoutToken = Guid.NewGuid().ToString("N"),
                BuyNowProductId = productId,
                BuyNowQuantity = productId.HasValue ? (quantity ?? 1) : null,
                SimulatedPaymentOutcome = "approve"
            };

            var (ok, errorMessage, _) = await PopulateCheckoutAsync(model, userId);
            if (!ok)
            {
                TempData["ErrorMessage"] = errorMessage;
                if (productId.HasValue)
                {
                    return RedirectToAction("Details", "Products", new { id = productId.Value });
                }

                return RedirectToAction("Index", "Cart");
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel model)
        {
            var userId = CartService.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            await _cartService.MergeGuestCartIfNeededAsync(userId);

            if (!string.IsNullOrWhiteSpace(model.CheckoutToken))
            {
                var existingOrder = await _context.Orders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o => o.CheckoutToken == model.CheckoutToken && o.UserId == userId);

                if (existingOrder != null)
                {
                    return RedirectToAction(nameof(Details), new { id = existingOrder.Id });
                }
            }

            var (ok, errorMessage, checkoutLines) = await PopulateCheckoutAsync(model, userId);
            if (!ok)
            {
                ModelState.AddModelError(string.Empty, errorMessage);
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (string.Equals(model.SimulatedPaymentOutcome, "decline", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "התשלום המדומה נדחה (סימולציית כישלון). לא נוצרה הזמנה, המלאי לא הופחת, והפריטים נשמרו בסל.");
                return View(model);
            }

            if (!string.Equals(model.SimulatedPaymentOutcome, "approve", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(
                    nameof(model.SimulatedPaymentOutcome),
                    "יש לבחור באפשרות תקינה לסימולציית התשלום.");
                return View(model);
            }

            var now = DateTime.UtcNow;

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // בדיקה חוזרת בתוך הטרנזקציה למניעת כפילות במקרה של שליחה מקבילית עם אותו CheckoutToken
                var duplicateOrder = await _context.Orders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o => o.CheckoutToken == model.CheckoutToken && o.UserId == userId);

                if (duplicateOrder != null)
                {
                    await transaction.RollbackAsync();
                    return RedirectToAction(nameof(Details), new { id = duplicateOrder.Id });
                }

                // הפחתת מלאי אטומית ומותנית במסד הנתונים (מונע מלאי שלילי בתחרות בין לקוחות)
                foreach (var line in checkoutLines.OrderBy(x => x.ProductId))
                {
                    var rowsAffected = await _context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Products SET StockQuantity = StockQuantity - {line.Quantity} WHERE Id = {line.ProductId} AND StockQuantity >= {line.Quantity} AND IsHidden = 0 AND IsDeleted = 0");

                    if (rowsAffected == 0)
                    {
                        await transaction.RollbackAsync();

                        var latestProduct = await _context.Products
                            .AsNoTracking()
                            .FirstOrDefaultAsync(p => p.Id == line.ProductId);

                        var stockError = latestProduct == null || latestProduct.IsHidden || latestProduct.IsDeleted
                            ? $"המוצר \"{line.ProductName}\" הוסר או הוסתר ואינו זמין יותר להזמנה."
                            : latestProduct.StockQuantity <= 0
                                ? $"המוצר \"{line.ProductName}\" אזל מהמלאי רגע לפני אישור ההזמנה."
                                : $"הכמות המבוקשת עבור \"{line.ProductName}\" עולה על המלאי הזמין כרגע ({latestProduct.StockQuantity} יחידות).";

                        ModelState.AddModelError(string.Empty, stockError);
                        await PopulateCheckoutAsync(model, userId);
                        return View(model);
                    }
                }

                var order = new Order
                {
                    UserId = userId,
                    CheckoutToken = model.CheckoutToken,
                    CreatedAt = now,
                    PaidAt = now,
                    Status = OrderStatus.Pending,
                    PaymentStatus = OrderPaymentStatus.Succeeded,
                    SubtotalAmount = model.SubtotalAmount,
                    DiscountAmount = model.DiscountAmount,
                    TotalAmount = model.TotalAmount,
                    CustomerName = model.CustomerName.Trim(),
                    CustomerPhone = model.CustomerPhone.Trim(),
                    ShippingAddress = model.ShippingAddress.Trim(),
                    Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim(),
                    Items = checkoutLines.Select(line => new OrderItem
                    {
                        ProductId = line.ProductId,
                        ProductNameSnapshot = line.ProductName,
                        UnitPriceSnapshot = line.UnitPrice,
                        DiscountPerUnitSnapshot = line.DiscountPerUnit,
                        FinalUnitPriceSnapshot = line.FinalUnitPrice,
                        Quantity = line.Quantity,
                        LineTotal = line.LineTotal
                    }).ToList()
                };

                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                // ניקוי הסל רק כשהרכישה בוצעה מתוך הסל (Buy Now משאיר את הסל שלם)
                if (!model.BuyNowProductId.HasValue)
                {
                    await _context.CartItems
                        .Where(ci => ci.Cart.UserId == userId)
                        .ExecuteDeleteAsync();
                }

                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"ההזמנה #{order.Id} אושרה ושולמה בהצלחה!";
                return RedirectToAction(nameof(Details), new { id = order.Id });
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();

                var raceOrder = await _context.Orders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o => o.CheckoutToken == model.CheckoutToken && o.UserId == userId);

                if (raceOrder != null)
                {
                    return RedirectToAction(nameof(Details), new { id = raceOrder.Id });
                }

                ModelState.AddModelError(string.Empty, "אירעה שגיאה בעת עיבוד ההזמנה. אנא נסו שוב.");
                await PopulateCheckoutAsync(model, userId);
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> MyOrders()
        {
            var userId = CartService.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            var orders = await _context.Orders
                .AsNoTracking()
                .Where(o => o.UserId == userId)
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new OrderSummaryViewModel
                {
                    Id = o.Id,
                    CreatedAt = o.CreatedAt,
                    Status = o.Status,
                    PaymentStatus = o.PaymentStatus,
                    TotalAmount = o.TotalAmount,
                    TotalUnits = o.Items.Sum(i => i.Quantity)
                })
                .ToListAsync();

            return View(orders);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var userId = CartService.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            var order = await _context.Orders
                .AsNoTracking()
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound("ההזמנה המבוקשת אינה קיימת.");
            }

            if (!string.Equals(order.UserId, userId, StringComparison.Ordinal))
            {
                return Forbid();
            }

            var vm = new OrderDetailsViewModel
            {
                Id = order.Id,
                CreatedAt = order.CreatedAt,
                PaidAt = order.PaidAt,
                Status = order.Status,
                PaymentStatus = order.PaymentStatus,
                CustomerName = order.CustomerName,
                CustomerPhone = order.CustomerPhone,
                ShippingAddress = order.ShippingAddress,
                Notes = order.Notes,
                SubtotalAmount = order.SubtotalAmount,
                DiscountAmount = order.DiscountAmount,
                TotalAmount = order.TotalAmount,
                Items = order.Items.Select(i => new OrderItemDetailsViewModel
                {
                    ProductId = i.ProductId,
                    ProductNameSnapshot = i.ProductNameSnapshot,
                    UnitPriceSnapshot = i.UnitPriceSnapshot,
                    DiscountPerUnitSnapshot = i.DiscountPerUnitSnapshot,
                    FinalUnitPriceSnapshot = i.FinalUnitPriceSnapshot,
                    Quantity = i.Quantity,
                    LineTotal = i.LineTotal
                }).ToList()
            };

            return View(vm);
        }

        // שליפה וחישוב מחדש של פריטי ה-Checkout, מחירים, הנחות ומלאי ישירות ממסד הנתונים
        private async Task<(bool Ok, string ErrorMessage, List<CheckoutItemViewModel> Lines)> PopulateCheckoutAsync(
            CheckoutViewModel model,
            string userId)
        {
            var now = DateTime.UtcNow;
            var lines = new List<CheckoutItemViewModel>();

            if (model.BuyNowProductId.HasValue)
            {
                var qty = model.BuyNowQuantity ?? 1;
                if (qty < 1)
                {
                    return (false, "יש לבחור כמות של יחידה אחת לפחות.", lines);
                }

                var product = await _context.Products
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id == model.BuyNowProductId.Value && !p.IsHidden && !p.IsDeleted);

                if (product == null)
                {
                    return (false, "המוצר המבוקש אינו קיים או שאינו זמין כרגע.", lines);
                }

                if (product.StockQuantity <= 0)
                {
                    return (false, $"המוצר \"{product.Name}\" אזל מהמלאי ואינו ניתן לרכישה.", lines);
                }

                if (qty > product.StockQuantity)
                {
                    return (false, $"הכמות המבוקשת ({qty}) עולה על המלאי הזמין של \"{product.Name}\" ({product.StockQuantity} יחידות).", lines);
                }

                var activePrice = product.GetEffectivePrice(now);
                var discountPerUnit = product.IsDiscountActive(now) ? product.Price - activePrice : 0m;

                lines.Add(new CheckoutItemViewModel
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Image = ProductCatalogHelper.ResolveExistingImage(_environment, product.Image),
                    UnitPrice = product.Price,
                    DiscountPerUnit = discountPerUnit,
                    FinalUnitPrice = activePrice,
                    Quantity = qty,
                    LineTotal = activePrice * qty
                });
            }
            else
            {
                var cartItems = await _context.CartItems
                    .AsNoTracking()
                    .Include(ci => ci.Product)
                    .Where(ci => ci.Cart.UserId == userId)
                    .OrderBy(ci => ci.Id)
                    .ToListAsync();

                if (cartItems.Count == 0)
                {
                    return (false, "סל הקניות שלך ריק. הוסיפו מוצרים לפני המעבר לתשלום.", lines);
                }

                foreach (var ci in cartItems)
                {
                    var product = ci.Product;
                    if (!product.IsVisibleInCatalog)
                    {
                        return (false, $"המוצר \"{product.Name}\" אינו זמין יותר בחנות. יש להסירו מהסל לפני התשלום.", lines);
                    }

                    if (product.StockQuantity <= 0)
                    {
                        return (false, $"המוצר \"{product.Name}\" אזל מהמלאי. יש להסירו מהסל לפני התשלום.", lines);
                    }

                    if (ci.Quantity > product.StockQuantity)
                    {
                        return (false, $"בסל שלך יש {ci.Quantity} יחידות מ-\"{product.Name}\", אך נותרו רק {product.StockQuantity} במלאי.", lines);
                    }

                    var activePrice = product.GetEffectivePrice(now);
                    var discountPerUnit = product.IsDiscountActive(now) ? product.Price - activePrice : 0m;

                    lines.Add(new CheckoutItemViewModel
                    {
                        ProductId = product.Id,
                        ProductName = product.Name,
                        Image = ProductCatalogHelper.ResolveExistingImage(_environment, product.Image),
                        UnitPrice = product.Price,
                        DiscountPerUnit = discountPerUnit,
                        FinalUnitPrice = activePrice,
                        Quantity = ci.Quantity,
                        LineTotal = activePrice * ci.Quantity
                    });
                }
            }

            model.Items = lines;
            model.SubtotalAmount = lines.Sum(x => x.UnitPrice * x.Quantity);
            model.DiscountAmount = lines.Sum(x => x.DiscountPerUnit * x.Quantity);
            model.TotalAmount = lines.Sum(x => x.LineTotal);

            return (true, string.Empty, lines);
        }
    }
}
