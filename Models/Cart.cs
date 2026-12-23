using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace OriyaCakes.Models
{
    // קובץ זה מייצג את סל הקניות האישי של לקוח רשום ומחובר במסד הנתונים (סל אחד לכל משתמש)
    public class Cart
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        public IdentityUser User { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<CartItem> Items { get; set; } = new List<CartItem>();
    }
}
