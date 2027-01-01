using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OriyaCakes.Data;
using OriyaCakes.Models;
using OriyaCakes.ViewModels;

namespace OriyaCakes.Controllers
{
    // קובץ זה מנהל את פאנל הניהול של בעלת העסק (מוצרים, מלאי, מבצעים, קטגוריות, לקוחות ועדכון סטטוס הזמנות) ומוגן לתפקיד Administrator בלבד
    [Authorize(Roles = "Administrator")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IWebHostEnvironment _environment;

        public AdminController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            IWebHostEnvironment environment)
        {
            _context = context;
            _userManager = userManager;
            _environment = environment;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? searchTerm = null, int? categoryId = null, string? visibilityFilter = null)
        {
            var now = DateTime.UtcNow;

            var allNonDeleted = await _context.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Where(p => !p.IsDeleted)
                .OrderByDescending(p => p.Id)
                .ToListAsync();

            var stats = new AdminDashboardStatsViewModel
            {
                ActiveProductsCount = allNonDeleted.Count,
                HiddenProductsCount = allNonDeleted.Count(p => p.IsHidden),
                OutOfStockCount = allNonDeleted.Count(p => p.StockQuantity == 0),
                ActiveDiscountsCount = allNonDeleted.Count(p => p.IsDiscountActive(now)),
                PendingOrdersCount = await _context.Orders.CountAsync(o => o.Status == OrderStatus.Pending)
            };

            IEnumerable<Product> filtered = allNonDeleted;

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                filtered = filtered.Where(p =>
                    p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.Category.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            if (categoryId.HasValue)
            {
                filtered = filtered.Where(p => p.CategoryId == categoryId.Value);
            }

            filtered = visibilityFilter switch
            {
                "visible" => filtered.Where(p => !p.IsHidden),
                "hidden" => filtered.Where(p => p.IsHidden),
                "out_of_stock" => filtered.Where(p => p.StockQuantity == 0),
                "on_sale" => filtered.Where(p => p.IsDiscountActive(now)),
                _ => filtered
            };

            var rows = filtered.Select(p =>
            {
                var specs = p.Specifications ?? string.Empty;
                return new AdminProductRowViewModel
                {
                    Id = p.Id,
                    Name = p.Name,
                    CategoryName = p.Category?.Name ?? string.Empty,
                    Image = ProductCatalogHelper.ResolveExistingImage(_environment, p.Image),
                    Price = p.Price,
                    DiscountPrice = p.DiscountPrice,
                    HasActiveDiscount = p.IsDiscountActive(now),
                    DiscountStartDate = p.DiscountStartDate,
                    DiscountEndDate = p.DiscountEndDate,
                    StockQuantity = p.StockQuantity,
                    IsHidden = p.IsHidden,
                    IsDairy = specs.Contains(Product.SpecKashrutDairy, StringComparison.Ordinal),
                    IsGlutenFree = specs.Contains(Product.SpecGlutenFreeYes, StringComparison.Ordinal)
                };
            }).ToList();

            var vm = new AdminProductsIndexViewModel
            {
                SearchTerm = searchTerm,
                CategoryId = categoryId,
                VisibilityFilter = visibilityFilter,
                Stats = stats,
                Categories = await GetCategorySelectListAsync(),
                Products = rows
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var vm = new AdminProductFormViewModel
            {
                StockQuantity = 1,
                IsDairy = true,
                Categories = await GetCategorySelectListAsync()
            };

            return View("ProductForm", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AdminProductFormViewModel model)
        {
            model.Categories = await GetCategorySelectListAsync();

            if (!await _context.Categories.AnyAsync(c => c.Id == model.CategoryId))
            {
                ModelState.AddModelError(nameof(model.CategoryId), "הקטגוריה שנבחרה אינה קיימת.");
            }

            var resolvedImage = await ResolveOrSaveProductImageAsync(model);
            if (!ModelState.IsValid || string.IsNullOrEmpty(resolvedImage))
            {
                return View("ProductForm", model);
            }

            var product = new Product
            {
                Name = model.Name.Trim(),
                Description = model.Description.Trim(),
                Image = resolvedImage,
                CategoryId = model.CategoryId,
                Price = model.Price,
                StockQuantity = model.StockQuantity,
                IsHidden = model.IsHidden,
                IsDeleted = false,
                Specifications = Product.FormatSpecifications(
                    model.IsDairy,
                    model.IsGlutenFree,
                    model.AdditionalSpecifications),
                DiscountPrice = model.DiscountPrice,
                DiscountStartDate = ToUtcFromLocal(model.DiscountStartDate),
                DiscountEndDate = ToUtcFromLocal(model.DiscountEndDate)
            };

            if (!ValidateProductEntity(product))
            {
                return View("ProductForm", model);
            }

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"המוצר \"{product.Name}\" נוסף בהצלחה לקטלוג.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

            if (product == null)
            {
                return NotFound("המוצר המבוקש אינו קיים או שהוסר.");
            }

            var (isDairy, isGlutenFree, additionalSpecs) = ParseSpecifications(product.Specifications);

            var vm = new AdminProductFormViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Image = product.Image,
                CategoryId = product.CategoryId,
                Price = product.Price,
                StockQuantity = product.StockQuantity,
                IsHidden = product.IsHidden,
                IsDairy = isDairy,
                IsGlutenFree = isGlutenFree,
                AdditionalSpecifications = additionalSpecs,
                DiscountPrice = product.DiscountPrice,
                DiscountStartDate = ToLocalTrimmed(product.DiscountStartDate),
                DiscountEndDate = ToLocalTrimmed(product.DiscountEndDate),
                Categories = await GetCategorySelectListAsync()
            };

            return View("ProductForm", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AdminProductFormViewModel model)
        {
            model.Categories = await GetCategorySelectListAsync();

            if (!model.Id.HasValue)
            {
                return BadRequest();
            }

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == model.Id.Value && !p.IsDeleted);

            if (product == null)
            {
                return NotFound("המוצר המבוקש אינו קיים או שהוסר.");
            }

            if (!await _context.Categories.AnyAsync(c => c.Id == model.CategoryId))
            {
                ModelState.AddModelError(nameof(model.CategoryId), "הקטגוריה שנבחרה אינה קיימת.");
            }

            var resolvedImage = await ResolveOrSaveProductImageAsync(model);
            if (!ModelState.IsValid || string.IsNullOrEmpty(resolvedImage))
            {
                return View("ProductForm", model);
            }

            product.Name = model.Name.Trim();
            product.Description = model.Description.Trim();
            product.Image = resolvedImage;
            product.CategoryId = model.CategoryId;
            product.Price = model.Price;
            product.StockQuantity = model.StockQuantity;
            product.IsHidden = model.IsHidden;
            product.Specifications = Product.FormatSpecifications(
                model.IsDairy,
                model.IsGlutenFree,
                model.AdditionalSpecifications);
            product.DiscountPrice = model.DiscountPrice;
            product.DiscountStartDate = ToUtcFromLocal(model.DiscountStartDate);
            product.DiscountEndDate = ToUtcFromLocal(model.DiscountEndDate);

            if (!ValidateProductEntity(product))
            {
                return View("ProductForm", model);
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"המוצר \"{product.Name}\" עודכן בהצלחה.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStockAndPrice(int id, decimal price, int stockQuantity)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

            if (product == null)
            {
                TempData["ErrorMessage"] = "המוצר המבוקש אינו קיים.";
                return RedirectToAction(nameof(Index));
            }

            if (price <= 0)
            {
                TempData["ErrorMessage"] = $"מחיר לא תקין עבור \"{product.Name}\". המחיר חייב להיות גדול מ-0.";
                return RedirectToAction(nameof(Index));
            }

            if (stockQuantity < 0)
            {
                TempData["ErrorMessage"] = $"מלאי לא תקין עבור \"{product.Name}\". כמות המלאי אינה יכולה להיות שלילית.";
                return RedirectToAction(nameof(Index));
            }

            if (product.DiscountPrice.HasValue && product.DiscountPrice.Value >= price)
            {
                TempData["ErrorMessage"] = $"לא ניתן לעדכן את מחיר \"{product.Name}\" ל-{price:N2} ₪ כי קיים לו מבצע במחיר {product.DiscountPrice.Value:N2} ₪. עדכני או נקי את המבצע בעריכת המוצר.";
                return RedirectToAction(nameof(Index));
            }

            product.Price = price;
            product.StockQuantity = stockQuantity;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"המחיר והמלאי של \"{product.Name}\" עודכנו ({price:N2} ₪, מלאי: {stockQuantity}).";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleHidden(int id)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

            if (product == null)
            {
                TempData["ErrorMessage"] = "המוצר המבוקש אינו קיים.";
                return RedirectToAction(nameof(Index));
            }

            product.IsHidden = !product.IsHidden;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = product.IsHidden
                ? $"המוצר \"{product.Name}\" הוסתר זמנית מהקטלוג."
                : $"המוצר \"{product.Name}\" הוחזר לתצוגה בקטלוג.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int id)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

            if (product == null)
            {
                TempData["ErrorMessage"] = "המוצר המבוקש אינו קיים.";
                return RedirectToAction(nameof(Index));
            }

            // הסרה לוגית בלבד — משאירה את היסטוריית ההזמנות ו-OrderItems שלמים ללא מחיקה פיזית
            product.IsDeleted = true;
            product.IsHidden = true;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"המוצר \"{product.Name}\" הוסר מהחנות (היסטוריית הזמנות קודמות נשמרה).";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Categories()
        {
            var vm = new AdminCategoriesViewModel
            {
                Categories = await LoadCategoryItemsAsync()
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(AdminCategoriesViewModel model)
        {
            var trimmedName = model.NewCategoryName?.Trim() ?? string.Empty;

            if (!ModelState.IsValid || string.IsNullOrWhiteSpace(trimmedName))
            {
                model.Categories = await LoadCategoryItemsAsync();
                return View("Categories", model);
            }

            var exists = await _context.Categories
                .AnyAsync(c => c.Name.Trim().ToLower() == trimmedName.ToLower());

            if (exists)
            {
                ModelState.AddModelError(nameof(model.NewCategoryName), "כבר קיימת קטגוריה בשם זה.");
                model.Categories = await LoadCategoryItemsAsync();
                return View("Categories", model);
            }

            _context.Categories.Add(new Category { Name = trimmedName });
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"הקטגוריה \"{trimmedName}\" נוספה בהצלחה.";
            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory(int id, string name)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                TempData["ErrorMessage"] = "הקטגוריה המבוקשת אינה קיימת.";
                return RedirectToAction(nameof(Categories));
            }

            var trimmed = name?.Trim() ?? string.Empty;
            if (trimmed.Length < 2 || trimmed.Length > 100)
            {
                TempData["ErrorMessage"] = "שם הקטגוריה חייב להכיל בין 2 ל-100 תווים.";
                return RedirectToAction(nameof(Categories));
            }

            var duplicate = await _context.Categories
                .AnyAsync(c => c.Id != id && c.Name.Trim().ToLower() == trimmed.ToLower());

            if (duplicate)
            {
                TempData["ErrorMessage"] = $"כבר קיימת קטגוריה בשם \"{trimmed}\".";
                return RedirectToAction(nameof(Categories));
            }

            category.Name = trimmed;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"שם הקטגוריה עודכן ל-\"{trimmed}\".";
            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var totalCategories = await _context.Categories.CountAsync();
            if (totalCategories <= 4)
            {
                TempData["ErrorMessage"] = "לא ניתן למחוק קטגוריה: לפי דרישות החנות חייבות להישאר לפחות 4 קטגוריות.";
                return RedirectToAction(nameof(Categories));
            }

            var category = await _context.Categories
                .Include(c => c.Products)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
            {
                TempData["ErrorMessage"] = "הקטגוריה המבוקשת אינה קיימת.";
                return RedirectToAction(nameof(Categories));
            }

            if (category.Products.Any())
            {
                TempData["ErrorMessage"] = $"לא ניתן למחוק את הקטגוריה \"{category.Name}\" כיוון שמשויכים אליה מוצרים.";
                return RedirectToAction(nameof(Categories));
            }

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"הקטגוריה \"{category.Name}\" נמחקה.";
            return RedirectToAction(nameof(Categories));
        }

        [HttpGet]
        public async Task<IActionResult> Orders(OrderStatus? status = null, string? userId = null)
        {
            var query = _context.Orders
                .AsNoTracking()
                .Include(o => o.User)
                .Include(o => o.Items)
                .AsQueryable();

            if (status.HasValue)
            {
                query = query.Where(o => o.Status == status.Value);
            }

            string? filteredEmail = null;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                query = query.Where(o => o.UserId == userId);
                filteredEmail = await _context.Users
                    .Where(u => u.Id == userId)
                    .Select(u => u.Email)
                    .FirstOrDefaultAsync();
            }

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new AdminOrderRowViewModel
                {
                    Id = o.Id,
                    CreatedAt = o.CreatedAt,
                    UserId = o.UserId,
                    CustomerEmail = o.User.Email ?? string.Empty,
                    CustomerName = o.CustomerName,
                    Status = o.Status,
                    PaymentStatus = o.PaymentStatus,
                    TotalAmount = o.TotalAmount,
                    TotalUnits = o.Items.Sum(i => i.Quantity)
                })
                .ToListAsync();

            var vm = new AdminOrdersViewModel
            {
                StatusFilter = status,
                UserIdFilter = userId,
                FilteredCustomerEmail = filteredEmail,
                Orders = orders
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> OrderDetails(int id)
        {
            var order = await _context.Orders
                .AsNoTracking()
                .Include(o => o.User)
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound("ההזמנה המבוקשת אינה קיימת.");
            }

            ViewBag.CustomerEmail = order.User?.Email ?? string.Empty;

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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(int id, OrderStatus status, string? returnUrl = null)
        {
            if (!Enum.IsDefined(typeof(OrderStatus), status))
            {
                TempData["ErrorMessage"] = "סטטוס ההזמנה שנבחר אינו תקין.";
                return RedirectToAction(nameof(Orders));
            }

            var order = await _context.Orders.FindAsync(id);
            if (order == null)
            {
                TempData["ErrorMessage"] = "ההזמנה המבוקשת אינה קיימת.";
                return RedirectToAction(nameof(Orders));
            }

            order.Status = status;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"סטטוס הזמנה #{order.Id} עודכן ל-{ProductCatalogHelper.GetOrderStatusLabel(status)}.";

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Orders));
        }

        [HttpGet]
        public async Task<IActionResult> Customers()
        {
            var users = await _context.Users
                .AsNoTracking()
                .OrderBy(u => u.Email)
                .ToListAsync();

            var orderStatsByUser = await _context.Orders
                .AsNoTracking()
                .Where(o => o.PaymentStatus == OrderPaymentStatus.Succeeded)
                .GroupBy(o => o.UserId)
                .Select(g => new
                {
                    UserId = g.Key,
                    Count = g.Count(),
                    TotalSpent = g.Sum(x => x.TotalAmount),
                    LastOrder = g.Max(x => x.CreatedAt)
                })
                .ToDictionaryAsync(x => x.UserId);

            var rows = new List<AdminCustomerRowViewModel>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                orderStatsByUser.TryGetValue(user.Id, out var stat);

                rows.Add(new AdminCustomerRowViewModel
                {
                    UserId = user.Id,
                    Email = user.Email ?? user.UserName ?? string.Empty,
                    RolesDisplay = roles.Count > 0 ? string.Join(", ", roles) : "Customer",
                    OrdersCount = stat?.Count ?? 0,
                    TotalSpent = stat?.TotalSpent ?? 0m,
                    LastOrderDate = stat?.LastOrder
                });
            }

            return View(rows);
        }

        private async Task<List<SelectListItem>> GetCategorySelectListAsync()
        {
            return await _context.Categories
                .AsNoTracking()
                .OrderBy(c => c.Id)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToListAsync();
        }

        private async Task<List<AdminCategoryItemViewModel>> LoadCategoryItemsAsync()
        {
            return await _context.Categories
                .AsNoTracking()
                .OrderBy(c => c.Id)
                .Select(c => new AdminCategoryItemViewModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    ActiveProductCount = c.Products.Count(p => !p.IsHidden && !p.IsDeleted),
                    TotalProductCount = c.Products.Count(p => !p.IsDeleted)
                })
                .ToListAsync();
        }

        private async Task<string?> ResolveOrSaveProductImageAsync(AdminProductFormViewModel model)
        {
            if (model.ImageFile != null && model.ImageFile.Length > 0)
            {
                var ext = Path.GetExtension(model.ImageFile.FileName).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".webp")
                {
                    ModelState.AddModelError(nameof(model.ImageFile), "פורמט תמונה לא נתמך.");
                    return null;
                }

                var productsFolder = Path.Combine(_environment.WebRootPath, "images", "products");
                Directory.CreateDirectory(productsFolder);

                var fileName = $"{Guid.NewGuid():N}{ext}";
                var fullPath = Path.Combine(productsFolder, fileName);

                await using (var stream = new FileStream(fullPath, FileMode.Create))
                {
                    await model.ImageFile.CopyToAsync(stream);
                }

                return $"images/products/{fileName}";
            }

            var resolved = ProductCatalogHelper.ResolveExistingImage(_environment, model.Image);
            if (resolved == null)
            {
                ModelState.AddModelError(
                    nameof(model.Image),
                    "התמונה שצוינה לא נמצאה תחת wwwroot/images. העלו קובץ תמונה או הזינו נתיב קיים.");
                return null;
            }

            return resolved.StartsWith("~/") ? resolved.Substring(2) : resolved;
        }

        private static (bool IsDairy, bool IsGlutenFree, string AdditionalSpecs) ParseSpecifications(string? specifications)
        {
            if (string.IsNullOrWhiteSpace(specifications))
            {
                return (true, false, string.Empty);
            }

            var isDairy = !specifications.Contains(Product.SpecKashrutPareve, StringComparison.Ordinal);
            var isGlutenFree = specifications.Contains(Product.SpecGlutenFreeYes, StringComparison.Ordinal);

            var extraLines = ProductCatalogHelper.SplitSpecificationLines(specifications)
                .Where(line =>
                    !line.StartsWith(Product.SpecKashrutPrefix, StringComparison.OrdinalIgnoreCase) &&
                    !line.StartsWith(Product.SpecGlutenFreePrefix, StringComparison.OrdinalIgnoreCase));

            return (isDairy, isGlutenFree, string.Join(Environment.NewLine, extraLines));
        }

        // אימות שדות וכללי המבצע של ישות המוצר מבלי לדרוש את אובייקט הניווט Category
        private bool ValidateProductEntity(Product product)
        {
            var results = new List<ValidationResult>();
            var isValid = Validator.TryValidateObject(
                product,
                new ValidationContext(product),
                results,
                validateAllProperties: true);

            foreach (var result in results)
            {
                if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
                {
                    ModelState.AddModelError(string.Empty, result.ErrorMessage);
                }
            }

            return isValid && ModelState.IsValid;
        }

        private static DateTime? ToUtcFromLocal(DateTime? localDateTime)
        {
            if (!localDateTime.HasValue)
            {
                return null;
            }

            var dt = localDateTime.Value;
            return DateTime.SpecifyKind(dt, DateTimeKind.Local).ToUniversalTime();
        }

        private static DateTime? ToLocalTrimmed(DateTime? utcDateTime)
        {
            if (!utcDateTime.HasValue)
            {
                return null;
            }

            var local = DateTime.SpecifyKind(utcDateTime.Value, DateTimeKind.Utc).ToLocalTime();
            return new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, DateTimeKind.Local);
        }
    }
}
