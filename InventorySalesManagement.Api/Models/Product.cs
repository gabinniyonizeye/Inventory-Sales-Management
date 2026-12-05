using System.ComponentModel.DataAnnotations;

namespace InventorySalesManagement.Api.Models
{
    public class Product
    {
        public int ProductId { get; set; }

        [Required(ErrorMessage = "Category is required.")]
        [Range(1, int.MaxValue, ErrorMessage = "Choose a category.")]
        public int CategoryId { get; set; }

        [Required(ErrorMessage = "Product name is required.")]
        [StringLength(150)]
        public string ProductName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selling price is required.")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Price must be greater than 0.")]
        public decimal SellingPrice { get; set; }

        [Required(ErrorMessage = "Unit is required.")]
        [StringLength(30)]
        public string Unit { get; set; } = string.Empty;

        [Required(ErrorMessage = "Reorder level is required.")]
        [Range(0, int.MaxValue, ErrorMessage = "Reorder level cannot be negative.")]
        public int ReorderLevel { get; set; }

        public bool IsActive { get; set; } = true;

        public string? CategoryName { get; set; }
        public int AvailableQuantity { get; set; }
    }
}
