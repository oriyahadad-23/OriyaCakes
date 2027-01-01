using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OriyaCakes.Data;
using OriyaCakes.Models;
using OriyaCakes.ViewModels;

namespace OriyaCakes.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public HomeController(ILogger<HomeController> logger,
            ApplicationDbContext context, IWebHostEnvironment environment)
        {
            _logger = logger;
            _context = context;
            _environment = environment;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? categoryId, bool showAll = false)
        {
            var now = DateTime.UtcNow;
            var visibleProducts = _context.Products.AsNoTracking()
                .Include(p => p.Category)
                .Where(p => !p.IsHidden && !p.IsDeleted);

            var categories = await _context.Categories.AsNoTracking()
                .OrderBy(c => c.Id)
                .Select(c => new HomeCategoryViewModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    ProductCount = c.Products.Count(p => !p.IsHidden && !p.IsDeleted),
                    Image = c.Products.Where(p => !p.IsHidden && !p.IsDeleted)
                        .OrderBy(p => p.Id).Select(p => p.Image).FirstOrDefault()
                }).ToListAsync();

            var selected = categories.FirstOrDefault(c => c.Id == categoryId);
            if (categoryId.HasValue && selected == null)
                return NotFound("הקטגוריה המבוקשת אינה קיימת.");

            var filtered = visibleProducts;
            if (categoryId.HasValue)
                filtered = filtered.Where(p => p.CategoryId == categoryId.Value);

            IQueryable<Product> ordered = filtered
                .OrderByDescending(p => p.StockQuantity > 0)
                .ThenByDescending(p => p.Id);

            if (!showAll && !categoryId.HasValue)
                ordered = ordered.Take(8);

            var dbProducts = await ordered.ToListAsync();

            var products = dbProducts
                .Select(p => ProductCatalogHelper.ToCardViewModel(p, now, 0, _environment))
                .ToList();

            string[] categoryImageExtensions = { ".png", ".jpg", ".jpeg", ".webp" };
            foreach (var category in categories)
            {
                var customImage = categoryImageExtensions
                    .Select(ext => ProductCatalogHelper.ResolveExistingImage(_environment, $"category-{category.Id}{ext}"))
                    .FirstOrDefault(path => path != null);

                category.Image = customImage
                    ?? ProductCatalogHelper.ResolveExistingImage(_environment, category.Image);
            }

            var model = new HomeViewModel
            {
                ProductCount = await visibleProducts.CountAsync(),
                Categories = categories,
                Products = products,
                SelectedCategoryId = categoryId,
                SelectedCategoryName = selected?.Name,
                ShowAll = showAll,
                HeroImage = ProductCatalogHelper.ResolveExistingImage(_environment, "frontcake.png")
                    ?? ProductCatalogHelper.ResolveExistingImage(_environment, "hero.jpg")
                    ?? products.FirstOrDefault(p => p.Image != null)?.Image
            };

            return View(model);
        }

        public IActionResult Privacy() => View();

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}