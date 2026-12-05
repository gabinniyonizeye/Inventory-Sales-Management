using System.ComponentModel.DataAnnotations;

namespace InventorySalesManagement.Api.Models
{
    public class Category
    {
        public int CategoryId { get; set; }

        [Required(ErrorMessage = "Category name is required.")]
        public string CategoryName { get; set; } = string.Empty;

        [StringLength(250)]
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
