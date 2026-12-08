using System.ComponentModel.DataAnnotations;

namespace InventorySalesManagement.Api.Models;

public class SaveBranchRequest
{
    [Required, StringLength(20, MinimumLength = 2)]
    public string BranchCode { get; set; } = "";

    [Required, StringLength(150, MinimumLength = 2)]
    public string BranchName { get; set; } = "";

    [Required, StringLength(80, MinimumLength = 2)]
    public string Country { get; set; } = "Rwanda";

    [Required, StringLength(80, MinimumLength = 2)]
    public string City { get; set; } = "Kigali";

    [StringLength(250)]
    public string? Address { get; set; }

    [Required, StringLength(10, MinimumLength = 3)]
    public string CurrencyCode { get; set; } = "RWF";

    [Required, StringLength(80, MinimumLength = 3)]
    public string TimeZoneId { get; set; } = "Africa/Kigali";

    public bool IsWarehouse { get; set; }
    public bool IsActive { get; set; } = true;
}

public class CreateTransferRequest
{
    [Range(1, int.MaxValue)]
    public int FromBranchId { get; set; }

    [Range(1, int.MaxValue)]
    public int ToBranchId { get; set; }

    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, 1000000)]
    public int Quantity { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }
}
