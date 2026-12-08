namespace InventorySalesManagement.Api.Models;

// One line of the receipt sent by the browser: which product, quantity, cost, and optional expiry.
public class ReceiptItemRequest
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal? UnitCost { get; set; }
    public DateTime? ExpiryDate { get; set; }
}

// The whole receipt sent by the browser.
public class CreateReceiptRequest
{
    public int SupplierId { get; set; }
    public int? BranchId { get; set; }
    public List<ReceiptItemRequest> Items { get; set; } = new List<ReceiptItemRequest>();
    public string? Notes { get; set; }
}

// One received line with its product, quantity, cost and expiry status (shown on receipt details).
public class ReceiptLineInfo
{
    public int StockBatchId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int QuantityReceived { get; set; }
    public int QuantityRemaining { get; set; }
    public decimal UnitCost { get; set; }
    public string? ExpiryDate { get; set; }
    public bool IsExpired { get; set; }
}

// Complete receipt details with all lines and batches.
public class ReceiptInfo
{
    public int StockReceiptId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string ReceivedByName { get; set; } = string.Empty;
    public DateTime ReceivedAt { get; set; }
    public string? Notes { get; set; }
    public List<ReceiptLineInfo> Lines { get; set; } = new List<ReceiptLineInfo>();
}

// A batch in the complete stock view (shows supplier, receipt, quantities, expiry).
public class BatchInfo
{
    public int StockBatchId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public int StockReceiptId { get; set; }
    public int QuantityReceived { get; set; }
    public int QuantityRemaining { get; set; }
    public decimal? UnitCost { get; set; }
    public string? ExpiryDate { get; set; }
    public bool IsExpired { get; set; }
    public bool IsNearExpiry { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelledByName { get; set; }
    public string? CancellationReason { get; set; }
}

// Supplier info for dropdowns (active suppliers only).
public class SupplierInfo
{
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
}
