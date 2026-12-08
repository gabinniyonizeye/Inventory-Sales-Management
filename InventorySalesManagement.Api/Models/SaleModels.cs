namespace InventorySalesManagement.Api.Models;

// One line of the sale sent by the browser: which product and how many.
public class SaleItemRequest
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}

// The whole sale sent by the browser.
public class CreateSaleRequest
{
    public int? BranchId { get; set; }
    public List<SaleItemRequest> Items { get; set; } = new List<SaleItemRequest>();
}

// A batch that supplied stock for a sold line (shown on the sale details).
public class SaleBatchInfo
{
    public int StockBatchId { get; set; }
    public int QuantityUsed { get; set; }
    public string? ExpiryDate { get; set; }
}

// One sold line with its price, total and the batches that were deducted.
public class SaleLineInfo
{
    public int SaleItemId { get; set; }
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public List<SaleBatchInfo> Batches { get; set; } = new List<SaleBatchInfo>();
}
