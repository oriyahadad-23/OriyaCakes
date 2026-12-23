using System.ComponentModel.DataAnnotations;

namespace OriyaCakes.Models
{
    public class Category
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;


        //אוסף מוצרים השייכים לקטגוריה 
        public ICollection<Product> Products { get; set; }
            = new List<Product>();
    }
}