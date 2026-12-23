using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OriyaCakes.Data;
using OriyaCakes.Models;
using OriyaCakes.ViewModels;

namespace OriyaCakes.Controllers
{
    // קובץ זה מנהל את קטלוג המוצרים, החיפוש, הסינון, המיון (כולל פופולריות) ודף פרטי המוצר
    public class ProductsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public ProductsController(ApplicationDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        [HttpGet]
        public async Task<IActionResult> Index([FromQuery] ProductCatalogViewModel filter)
        {
            var now = DateTime.UtcNow;

            var categories = await _context.Categories.AsNoTracking()
                .OrderBy(c => c.Id)
                .Select(c => new CategoryFilterItemViewModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    ProductCount = c.Products.Count(p => !p.IsHidden && !p.IsDeleted)
                })
                .ToListAsync();

            var selectedCategory = filter.CategoryId.HasValue
                ? categories.FirstOrDefault(c => c.Id == filter.CategoryId.Value)
                : null;

            if (filter.CategoryId.HasValue && selectedCategory == null)
            {
                return NotFound("הקטגוריה המבוקשת אינה קיימת.");
            }

            if (filter.MinPrice.HasValue && filter.MaxPrice.HasValue && filter.MinPrice.Value > filter.MaxPrice.Value)
            {
                ModelState.AddModelError(
                    nameof(filter.MaxPrice),
                    "המחיר המקסימלי חייב להיות גדול או שווה למחיר המינימלי.");
            }

            var visibleProducts = _context.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Where(p => !p.IsHidden && !p.IsDeleted);

            var totalVisibleCount = await visibleProducts.CountAsync();

            if (!ModelState.IsValid)
            {
                filter.Categories = categories;
                filter.SelectedCategoryName = selectedCategory?.Name;
                filter.TotalVisibleProductsCount = totalVisibleCount;
                filter.FilteredProductsCount = 0;
                filter.Products = new List<ProductCardViewModel>();
                return View(filter);
            }

            var query = visibleProducts;

            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            {
                var term = filter.SearchTerm.Trim();
                query = query.Where(p =>
                    p.Name.Contains(term) ||
                    p.Description.Contains(term) ||
                    p.Specifications.Contains(term) ||
                    p.Category.Name.Contains(term));
            }

            if (filter.CategoryId.HasValue)
            {
                query = query.Where(p => p.CategoryId == filter.CategoryId.Value);
            }

            if (string.Equals(filter.Kashrut, "dairy", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(p => p.Specifications.Contains(Product.SpecKashrutDairy));
            }
            else if (string.Equals(filter.Kashrut, "pareve", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(p => p.Specifications.Contains(Product.SpecKashrutPareve));
            }

            if (filter.GlutenFreeOnly)
            {
                query = query.Where(p => p.Specifications.Contains(Product.SpecGlutenFreeYes));
            }

            if (filter.InStockOnly)
            {
                query = query.Where(p => p.StockQuantity > 0);
            }

            if (filter.OnSaleOnly)
            {
                query = query.Where(p =>
                    p.DiscountPrice.HasValue &&
                    p.DiscountStartDate.HasValue &&
                    p.DiscountEndDate.HasValue &&
                    p.DiscountPrice.Value > 0 &&
                    p.DiscountPrice.Value < p.Price &&
                    p.DiscountEndDate.Value > p.DiscountStartDate.Value &&
                    p.DiscountStartDate.Value <= now &&
                    p.DiscountEndDate.Value >= now);
            }

            if (filter.MinPrice.HasValue)
            {
                var min = filter.MinPrice.Value;
                query = query.Where(p =>
                    ((p.DiscountPrice.HasValue &&
                      p.DiscountStartDate.HasValue &&
                      p.DiscountEndDate.HasValue &&
                      p.DiscountPrice.Value > 0 &&
                      p.DiscountPrice.Value < p.Price &&
                      p.DiscountEndDate.Value > p.DiscountStartDate.Value &&
                      p.DiscountStartDate.Value <= now &&
                      p.DiscountEndDate.Value >= now)
                        ? p.DiscountPrice.Value
                        : p.Price) >= min);
            }

            if (filter.MaxPrice.HasValue)
            {
                var max = filter.MaxPrice.Value;
                query = query.Where(p =>
                    ((p.DiscountPrice.HasValue &&
                      p.DiscountStartDate.HasValue &&
                      p.DiscountEndDate.HasValue &&
                      p.DiscountPrice.Value > 0 &&
                      p.DiscountPrice.Value < p.Price &&
                      p.DiscountEndDate.Value > p.DiscountStartDate.Value &&
                      p.DiscountStartDate.Value <= now &&
                      p.DiscountEndDate.Value >= now)
                        ? p.DiscountPrice.Value
                        : p.Price) <= max);
            }

            // שליפת המוצרים כולל חישוב פופולריות לפי סך היחידות שנמכרו בהזמנות ששולמו בהצלחה
            var projected = query.Select(p => new
            {
                Product = p,
                EffectivePrice = (p.DiscountPrice.HasValue &&
                                  p.DiscountStartDate.HasValue &&
                                  p.DiscountEndDate.HasValue &&
                                  p.DiscountPrice.Value > 0 &&
                                  p.DiscountPrice.Value < p.Price &&
                                  p.DiscountEndDate.Value > p.DiscountStartDate.Value &&
                                  p.DiscountStartDate.Value <= now &&
                                  p.DiscountEndDate.Value >= now)
                    ? p.DiscountPrice.Value
                    : p.Price,
                UnitsSold = p.OrderItems
                    .Where(oi => oi.Order.PaymentStatus == OrderPaymentStatus.Succeeded)
                    .Sum(oi => (int?)oi.Quantity) ?? 0
            });

            projected = filter.SortBy switch
            {
                "price_asc" => projected
                    .OrderBy(x => x.EffectivePrice)
                    .ThenByDescending(x => x.Product.StockQuantity > 0)
                    .ThenBy(x => x.Product.Id),
                "price_desc" => projected
                    .OrderByDescending(x => x.EffectivePrice)
                    .ThenByDescending(x => x.Product.StockQuantity > 0)
                    .ThenBy(x => x.Product.Id),
                "popularity" => projected
                    .OrderByDescending(x => x.UnitsSold)
                    .ThenByDescending(x => x.Product.StockQuantity > 0)
                    .ThenByDescending(x => x.Product.Id),
                _ => projected
                    .OrderByDescending(x => x.Product.StockQuantity > 0)
                    .ThenByDescending(x => x.Product.Id)
            };

            var results = await projected.ToListAsync();

            var cards = results
                .Select(x => ProductCatalogHelper.ToCardViewModel(
                    x.Product,
                    now,
                    x.UnitsSold,
                    _environment))
                .ToList();

            filter.Categories = categories;
            filter.SelectedCategoryName = selectedCategory?.Name;
            filter.TotalVisibleProductsCount = totalVisibleCount;
            filter.FilteredProductsCount = cards.Count;
            filter.Products = cards;

            return View(filter);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var now = DateTime.UtcNow;

            var product = await _context.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id && !p.IsHidden && !p.IsDeleted);

            if (product == null)
            {
                return NotFound("המוצר המבוקש אינו קיים או שאינו זמין כרגע.");
            }

            var unitsSold = await _context.OrderItems
                .AsNoTracking()
                .Where(oi => oi.ProductId == id && oi.Order.PaymentStatus == OrderPaymentStatus.Succeeded)
                .SumAsync(oi => (int?)oi.Quantity) ?? 0;

            var related = await _context.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Where(p => !p.IsHidden && !p.IsDeleted && p.CategoryId == product.CategoryId && p.Id != product.Id)
                .OrderByDescending(p => p.StockQuantity > 0)
                .ThenByDescending(p => p.Id)
                .Take(4)
                .ToListAsync();

            var vm = new ProductDetailsViewModel
            {
                Product = ProductCatalogHelper.ToCardViewModel(product, now, unitsSold, _environment),
                SpecificationLines = ProductCatalogHelper.SplitSpecificationLines(product.Specifications),
                RelatedProducts = related
                    .Select(p => ProductCatalogHelper.ToCardViewModel(p, now, 0, _environment))
                    .ToList()
            };

            return View(vm);
        }
    }
}
