namespace OriyaCakes.ViewModels
{
    public class HomeViewModel
    {
        public int ProductCount { get; set; }
        public int? SelectedCategoryId { get; set; }
        public string? SelectedCategoryName { get; set; }
        public bool ShowAll { get; set; }
        public string? HeroImage { get; set; }
        public List<HomeCategoryViewModel> Categories { get; set; } = new();
        public List<ProductCardViewModel> Products { get; set; } = new();
    }

    public class HomeCategoryViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int ProductCount { get; set; }
        public string? Image { get; set; }
    }
}
