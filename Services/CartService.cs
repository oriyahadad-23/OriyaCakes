using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OriyaCakes.Data;
using OriyaCakes.Models;
using OriyaCakes.ViewModels;

namespace OriyaCakes.Services
{
    // קובץ זה מרכז את ניהול סל הקניות עבור אורחים (ב-Session לפי מעבדה 2) ועבור לקוחות מחוברים (במסד הנתונים), כולל מיזוג סל אורח בעת התחברות
    public class CartService
    {
        private const string SessionCartKey = "OriyaCakes.GuestCart";

        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IWebHostEnvironment _environment;

        public CartService(
            ApplicationDbContext context,
            IHttpContextAccessor httpContextAccessor,
            IWebHostEnvironment environment)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
            _environment = environment;
        }

        private class SessionCartItem
        {
            public int ProductId { get; set; }
            public int Quantity { get; set; }
        }

        public static string? GetUserId(ClaimsPrincipal user)
        {
            if (user?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            return user.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        // מיזוג סל אורח מה-Session לתוך סל הלקוח במסד הנתונים ברגע שהלקוח מחובר
        public async Task MergeGuestCartIfNeededAsync(string userId)
        {
            var guestItems = ReadSessionCart();
            if (guestItems.Count == 0)
            {
                return;
            }

            var productIds = guestItems.Select(x => x.ProductId).Distinct().ToList();
            var availableProducts = await _context.Products
                .AsNoTracking()
                .Where(p => productIds.Contains(p.Id) && !p.IsHidden && !p.IsDeleted && p.StockQuantity > 0)
                .ToDictionaryAsync(p => p.Id);

            if (availableProducts.Count > 0)
            {
                var cart = await _context.Carts
                    .Include(c => c.Items)
                    .FirstOrDefaultAsync(c => c.UserId == userId);

                if (cart == null)
                {
                    cart = new Cart
                    {
                        UserId = userId,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _context.Carts.Add(cart);
                }

                foreach (var entry in guestItems)
                {
                    if (!availableProducts.TryGetValue(entry.ProductId, out var product) || entry.Quantity <= 0)
                    {
                        continue;
                    }

                    var existingItem = cart.Items.FirstOrDefault(i => i.ProductId == entry.ProductId);
                    if (existingItem != null)
                    {
                        var mergedQty = Math.Min(product.StockQuantity, existingItem.Quantity + entry.Quantity);
                        existingItem.Quantity = Math.Max(1, mergedQty);
                    }
                    else
                    {
                        cart.Items.Add(new CartItem
                        {
                            ProductId = entry.ProductId,
                            Quantity = Math.Min(product.StockQuantity, entry.Quantity),
                            AddedAt = DateTime.UtcNow
                        });
                    }
                }

                cart.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            ClearSessionCart();
        }

        public async Task<int> GetCartItemCountAsync(ClaimsPrincipal user)
        {
            var userId = GetUserId(user);
            if (!string.IsNullOrEmpty(userId))
            {
                await MergeGuestCartIfNeededAsync(userId);
                return await _context.CartItems
                    .AsNoTracking()
                    .Where(ci => ci.Cart.UserId == userId && !ci.Product.IsHidden && !ci.Product.IsDeleted)
                    .SumAsync(ci => (int?)ci.Quantity) ?? 0;
            }

            var guestItems = ReadSessionCart();
            return guestItems.Where(x => x.Quantity > 0).Sum(x => x.Quantity);
        }

        public async Task<CartViewModel> GetCartViewModelAsync(ClaimsPrincipal user)
        {
            var userId = GetUserId(user);
            var now = DateTime.UtcNow;
            var vm = new CartViewModel();

            List<(int ProductId, int Quantity)> rawItems;

            if (!string.IsNullOrEmpty(userId))
            {
                await MergeGuestCartIfNeededAsync(userId);
                var dbItems = await _context.CartItems
                    .AsNoTracking()
                    .Where(ci => ci.Cart.UserId == userId)
                    .OrderBy(ci => ci.Id)
                    .Select(ci => new { ci.ProductId, ci.Quantity })
                    .ToListAsync();

                rawItems = dbItems.Select(x => (x.ProductId, x.Quantity)).ToList();
            }
            else
            {
                rawItems = ReadSessionCart()
                    .Where(x => x.Quantity > 0)
                    .Select(x => (x.ProductId, x.Quantity))
                    .ToList();
            }

            if (rawItems.Count == 0)
            {
                return vm;
            }

            var productIds = rawItems.Select(x => x.ProductId).Distinct().ToList();
            var productsById = await _context.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            foreach (var raw in rawItems)
            {
                if (!productsById.TryGetValue(raw.ProductId, out var product))
                {
                    continue;
                }

                var isVisible = product.IsVisibleInCatalog;
                var hasStock = product.StockQuantity > 0;
                var enoughStock = product.StockQuantity >= raw.Quantity;
                var isAvailable = isVisible && hasStock && enoughStock;

                string? notice = null;
                if (!isVisible)
                {
                    notice = "המוצר אינו זמין יותר בחנות. יש להסירו מהסל לפני התשלום.";
                }
                else if (!hasStock)
                {
                    notice = "המוצר אזל מהמלאי. יש להסירו מהסל לפני התשלום.";
                }
                else if (!enoughStock)
                {
                    notice = $"נותרו רק {product.StockQuantity} יחידות במלאי. יש לעדכן את הכמות לפני התשלום.";
                }

                if (!isAvailable)
                {
                    vm.HasUnavailableItems = true;
                }

                var hasDiscount = product.IsDiscountActive(now);
                var activePrice = product.GetEffectivePrice(now);
                var discountPerUnit = hasDiscount ? product.Price - activePrice : 0m;

                var lineSubtotal = product.Price * raw.Quantity;
                var lineDiscount = discountPerUnit * raw.Quantity;
                var lineTotal = activePrice * raw.Quantity;

                vm.Items.Add(new CartItemViewModel
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    CategoryName = product.Category?.Name ?? string.Empty,
                    Image = ProductCatalogHelper.ResolveExistingImage(_environment, product.Image),
                    UnitPrice = product.Price,
                    ActiveUnitPrice = activePrice,
                    DiscountPerUnit = discountPerUnit,
                    HasActiveDiscount = hasDiscount,
                    Quantity = raw.Quantity,
                    StockQuantity = product.StockQuantity,
                    IsAvailable = isAvailable,
                    AvailabilityNotice = notice,
                    LineSubtotal = lineSubtotal,
                    LineDiscount = lineDiscount,
                    LineTotal = lineTotal
                });

                vm.TotalQuantity += raw.Quantity;
                vm.SubtotalAmount += lineSubtotal;
                vm.DiscountAmount += lineDiscount;
                vm.TotalAmount += lineTotal;
            }

            return vm;
        }

        public async Task<(bool Success, string Message)> AddToCartAsync(ClaimsPrincipal user, int productId, int quantity)
        {
            if (quantity < 1)
            {
                return (false, "יש לבחור כמות של יחידה אחת לפחות.");
            }

            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == productId && !p.IsHidden && !p.IsDeleted);

            if (product == null)
            {
                return (false, "המוצר המבוקש אינו קיים או שאינו זמין כרגע.");
            }

            if (product.StockQuantity <= 0)
            {
                return (false, $"המוצר \"{product.Name}\" אזל מהמלאי ואינו זמין להזמנה.");
            }

            var userId = GetUserId(user);
            if (!string.IsNullOrEmpty(userId))
            {
                await MergeGuestCartIfNeededAsync(userId);

                var cart = await _context.Carts
                    .Include(c => c.Items)
                    .FirstOrDefaultAsync(c => c.UserId == userId);

                if (cart == null)
                {
                    cart = new Cart
                    {
                        UserId = userId,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _context.Carts.Add(cart);
                }

                var existingItem = cart.Items.FirstOrDefault(i => i.ProductId == productId);
                var desiredQuantity = (existingItem?.Quantity ?? 0) + quantity;

                if (desiredQuantity > product.StockQuantity)
                {
                    return (false, $"לא ניתן להוסיף כמות זו. נותרו רק {product.StockQuantity} יחידות במלאי של \"{product.Name}\".");
                }

                if (existingItem != null)
                {
                    existingItem.Quantity = desiredQuantity;
                }
                else
                {
                    cart.Items.Add(new CartItem
                    {
                        ProductId = productId,
                        Quantity = quantity,
                        AddedAt = DateTime.UtcNow
                    });
                }

                cart.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }
            else
            {
                var sessionItems = ReadSessionCart();
                var existing = sessionItems.FirstOrDefault(i => i.ProductId == productId);
                var desiredQuantity = (existing?.Quantity ?? 0) + quantity;

                if (desiredQuantity > product.StockQuantity)
                {
                    return (false, $"לא ניתן להוסיף כמות זו. נותרו רק {product.StockQuantity} יחידות במלאי של \"{product.Name}\".");
                }

                if (existing != null)
                {
                    existing.Quantity = desiredQuantity;
                }
                else
                {
                    sessionItems.Add(new SessionCartItem { ProductId = productId, Quantity = quantity });
                }

                WriteSessionCart(sessionItems);
            }

            return (true, $"\"{product.Name}\" נוסף לסל הקניות.");
        }

        public async Task<(bool Success, string Message)> UpdateQuantityAsync(ClaimsPrincipal user, int productId, int quantity)
        {
            if (quantity < 1)
            {
                return (false, "הכמות חייבת להיות לפחות 1. להסרת מוצר לחצו על כפתור ההסרה.");
            }

            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == productId && !p.IsHidden && !p.IsDeleted);

            if (product == null || product.StockQuantity <= 0)
            {
                return (false, "המוצר אינו זמין יותר במלאי. מומלץ להסיר אותו מהסל.");
            }

            if (quantity > product.StockQuantity)
            {
                return (false, $"אין מספיק מלאי זמין עבור \"{product.Name}\" (נותרו {product.StockQuantity} יחידות).");
            }

            var userId = GetUserId(user);
            if (!string.IsNullOrEmpty(userId))
            {
                var item = await _context.CartItems
                    .Include(ci => ci.Cart)
                    .FirstOrDefaultAsync(ci => ci.Cart.UserId == userId && ci.ProductId == productId);

                if (item == null)
                {
                    return (false, "הפריט לא נמצא בסל הקניות.");
                }

                item.Quantity = quantity;
                item.Cart.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }
            else
            {
                var sessionItems = ReadSessionCart();
                var item = sessionItems.FirstOrDefault(i => i.ProductId == productId);
                if (item == null)
                {
                    return (false, "הפריט לא נמצא בסל הקניות.");
                }

                item.Quantity = quantity;
                WriteSessionCart(sessionItems);
            }

            return (true, $"הכמות עבור \"{product.Name}\" עודכנה ל-{quantity}.");
        }

        public async Task<(bool Success, string Message)> RemoveFromCartAsync(ClaimsPrincipal user, int productId)
        {
            var userId = GetUserId(user);
            if (!string.IsNullOrEmpty(userId))
            {
                var item = await _context.CartItems
                    .Include(ci => ci.Cart)
                    .FirstOrDefaultAsync(ci => ci.Cart.UserId == userId && ci.ProductId == productId);

                if (item == null)
                {
                    return (false, "הפריט לא נמצא בסל.");
                }

                item.Cart.UpdatedAt = DateTime.UtcNow;
                _context.CartItems.Remove(item);
                await _context.SaveChangesAsync();
            }
            else
            {
                var sessionItems = ReadSessionCart();
                var removed = sessionItems.RemoveAll(i => i.ProductId == productId);
                if (removed == 0)
                {
                    return (false, "הפריט לא נמצא בסל.");
                }

                WriteSessionCart(sessionItems);
            }

            return (true, "הפריט הוסר מסל הקניות.");
        }

        private List<SessionCartItem> ReadSessionCart()
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            if (session == null)
            {
                return new List<SessionCartItem>();
            }

            var json = session.GetString(SessionCartKey);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new List<SessionCartItem>();
            }

            try
            {
                return JsonSerializer.Deserialize<List<SessionCartItem>>(json) ?? new List<SessionCartItem>();
            }
            catch (JsonException)
            {
                return new List<SessionCartItem>();
            }
        }

        private void WriteSessionCart(List<SessionCartItem> items)
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            if (session == null)
            {
                return;
            }

            if (items.Count == 0)
            {
                session.Remove(SessionCartKey);
                return;
            }

            session.SetString(SessionCartKey, JsonSerializer.Serialize(items));
        }

        private void ClearSessionCart()
        {
            _httpContextAccessor.HttpContext?.Session?.Remove(SessionCartKey);
        }
    }
}
