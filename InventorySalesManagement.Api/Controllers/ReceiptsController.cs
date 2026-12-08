using System.Data;
using System.Security.Claims;
using System.Text.Json;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

// Stock receipt management: create receipts with multiple product lines, view history and details.
// Administrator only.
[ApiController]
[Route("api/receipts")]
[Authorize(Roles = "Administrator")]
public class ReceiptsController : ControllerBase
{
    private readonly IConfiguration configuration;
    private readonly IDataCacheService cacheService;

    public ReceiptsController(IConfiguration configuration, IDataCacheService cacheService)
    {
        this.configuration = configuration;
        this.cacheService = cacheService;
    }

    // GET /api/receipts/suppliers
    // Get active suppliers for the receipt form dropdown
    [HttpGet("suppliers")]
    public IActionResult GetSuppliers()
    {
        List<SupplierInfo> suppliers = new List<SupplierInfo>();

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.Supplier_GetAll");
            command.Parameters.Add("@SearchTerm", SqlDbType.NVarChar, 150).Value = DBNull.Value;

            using SqlDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                bool isActive = (bool)reader["IsActive"];
                if (isActive)
                {
                    suppliers.Add(new SupplierInfo
                    {
                        SupplierId = Convert.ToInt32(reader["SupplierId"]),
                        SupplierName = Convert.ToString(reader["SupplierName"]) ?? string.Empty
                    });
                }
            }

            return Ok(suppliers);
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }

    // GET /api/receipts/products
    // Get all active products for the receipt form
    [HttpGet("products")]
    public IActionResult GetProducts()
    {
        List<object> products = new List<object>();

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.Product_GetAll");

            using SqlDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                bool isActive = (bool)reader["IsActive"];
                if (isActive)
                {
                    products.Add(new
                    {
                        productId = Convert.ToInt32(reader["ProductId"]),
                        productName = Convert.ToString(reader["ProductName"]),
                        unit = Convert.ToString(reader["Unit"]),
                        categoryName = Convert.ToString(reader["CategoryName"])
                    });
                }
            }

            return Ok(products);
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }

    // POST /api/receipts
    // Create a new stock receipt with multiple product lines
    [HttpPost]
    public IActionResult Create([FromBody] CreateReceiptRequest request)
    {
        // 1. Validate the request
        if (request == null)
            return BadRequest(new { message = "Receipt data is required." });

        if (request.SupplierId <= 0)
            return BadRequest(new { message = "Please select a valid supplier." });

        if (request.Items == null || request.Items.Count == 0)
            return BadRequest(new { message = "Add at least one product line to the receipt." });

        if (request.Items.Count > 100)
            return BadRequest(new { message = "A receipt can have at most 100 product lines." });

        // Validate each item
        for (int i = 0; i < request.Items.Count; i++)
        {
            ReceiptItemRequest item = request.Items[i];
            if (item == null)
                return BadRequest(new { message = "Every receipt line must contain product, quantity and cost." });

            if (item.ProductId <= 0)
                return BadRequest(new { message = "Choose a valid product for every line." });

            if (item.Quantity <= 0)
                return BadRequest(new { message = "Quantities must be greater than zero." });

            if (item.Quantity > 1000000)
                return BadRequest(new { message = "A quantity is too large." });

            if (!item.UnitCost.HasValue || item.UnitCost.Value < 0)
                return BadRequest(new { message = "Enter a unit cost that is zero or greater." });
        }

        // 2. Find who is receiving (saved in the login cookie)
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
            return Unauthorized(new { message = "Please sign in again." });

        // 3. Prepare the JSON for the stored procedure
        // The JSON should contain product lines with productId, quantity, unitCost, expiryDate
        var lines = request.Items.Select(item => new
        {
            productId = item.ProductId,
            quantity = item.Quantity,
            unitCost = item.UnitCost,
            expiryDate = item.ExpiryDate?.ToString("yyyy-MM-dd")
        }).ToList();

        string itemsJson = JsonSerializer.Serialize(lines);

        try
        {
            // 4. The stored procedure checks suppliers, products and stock, then saves everything or nothing
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.StockReceipt_Create");

            command.Parameters.Add("@SupplierId", SqlDbType.Int).Value = request.SupplierId;
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            command.Parameters.Add("@Items", SqlDbType.NVarChar, -1).Value = itemsJson;
            command.Parameters.Add("@Notes", SqlDbType.NVarChar, 250).Value =
                string.IsNullOrWhiteSpace(request.Notes) ? DBNull.Value : (object)request.Notes.Trim();
            command.Parameters.Add("@BranchId", SqlDbType.Int).Value = request.BranchId ?? 1;

            using SqlDataReader reader = command.ExecuteReader();
            if (reader.Read() && int.TryParse(reader[0].ToString(), out int newReceiptId))

            {
                cacheService.InvalidateAll();
                return CreatedAtAction(nameof(GetById), new { id = newReceiptId },
                    new { message = "Receipt created successfully.", receiptId = newReceiptId });
            }

            return BadRequest(new { message = "Failed to create receipt. Please check supplier and products." });
        }
        catch (SqlException ex) when (ex.Number == 50004 || ex.Number == 50005 || ex.Number == 50006)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The receipt could not be saved." });
        }
    }

    // GET /api/receipts
    // List all stock receipts (receipt history)
    [HttpGet]
    public IActionResult GetAll()
    {
        List<object> receipts = new List<object>();

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = new SqlCommand("SELECT r.StockReceiptId,r.ReceivedAt,r.Notes,s.SupplierName,u.FullName AS ReceivedByName,r.IsCancelled,r.CancelledAt,r.CancellationReason,c.FullName AS CancelledByName FROM dbo.StockReceipts r JOIN dbo.Suppliers s ON s.SupplierId=r.SupplierId JOIN dbo.Users u ON u.UserId=r.ReceivedByUserId LEFT JOIN dbo.Users c ON c.UserId=r.CancelledByUserId ORDER BY r.ReceivedAt DESC, r.StockReceiptId DESC", connection);

            using SqlDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                receipts.Add(new
                {
                    stockReceiptId = Convert.ToInt32(reader["StockReceiptId"]),
                    supplierName = Convert.ToString(reader["SupplierName"]),
                    receivedByName = Convert.ToString(reader["ReceivedByName"]),
                    receivedAt = Convert.ToDateTime(reader["ReceivedAt"]),
                    notes = reader["Notes"] == DBNull.Value ? null : Convert.ToString(reader["Notes"]),
                    isCancelled = Convert.ToBoolean(reader["IsCancelled"]),
                    cancelledAt = reader["CancelledAt"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["CancelledAt"]),
                    cancelledByName = reader["CancelledByName"] == DBNull.Value ? null : Convert.ToString(reader["CancelledByName"]),
                    cancellationReason = reader["CancellationReason"] == DBNull.Value ? null : Convert.ToString(reader["CancellationReason"])
                });
            }

            return Ok(receipts);
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }

    // Cancel an unused receipt; SQL checks and removes its stock atomically.
    [HttpPost("{id:int}/cancel")]
    public IActionResult Cancel(int id, CancelRecordRequest request)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid receipt ID." });
        string reason = request.Reason?.Trim() ?? "";
        if (reason.Length == 0 || reason.Length > 250)
            return BadRequest(new { message = "Enter a reason between 1 and 250 characters." });
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
            return Unauthorized(new { message = "Please sign in again." });

        try
        {
            using SqlConnection connection = new Database(configuration).OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.usp_CancelStockReceipt");
            command.Parameters.Add("@StockReceiptId", SqlDbType.Int).Value = id;
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            command.Parameters.Add("@Reason", SqlDbType.NVarChar, 250).Value = reason;
            command.ExecuteNonQuery();
            cacheService.InvalidateAll();
            return Ok(new { message = "Receipt cancelled and its stock removed." });
        }
        catch (SqlException ex) when (ex.Number == 50020) { return NotFound(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number == 50021 || ex.Number == 50025) { return Conflict(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number == 50022) { return BadRequest(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number == 50023) { return StatusCode(403, new { message = ex.Message }); }
        catch (SqlException) { return StatusCode(500, new { message = "The receipt could not be cancelled." }); }
    }

    // GET /api/receipts/{id}
    // Get receipt details with all lines and batches
    [HttpGet("{id}")]
    public IActionResult GetById(int id)
    {
        if (id <= 0)
            return BadRequest(new { message = "Invalid receipt ID." });

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.StockReceipt_GetById");
            command.Parameters.Add("@StockReceiptId", SqlDbType.Int).Value = id;

            using SqlDataReader reader = command.ExecuteReader();

            // First result set: Receipt header
            if (!reader.Read())
                return NotFound(new { message = "Receipt not found." });

            ReceiptInfo receipt = new ReceiptInfo
            {
                StockReceiptId = Convert.ToInt32(reader["StockReceiptId"]),
                SupplierName = Convert.ToString(reader["SupplierName"]) ?? string.Empty,
                ReceivedByName = Convert.ToString(reader["ReceivedByName"]) ?? string.Empty,
                ReceivedAt = Convert.ToDateTime(reader["ReceivedAt"]),
                Notes = reader["Notes"] == DBNull.Value ? null : Convert.ToString(reader["Notes"]),
                Lines = new List<ReceiptLineInfo>()
            };

            // Move to second result set: Batches/Lines
            if (reader.NextResult())
            {
                while (reader.Read())
                {
                    DateTime? expiryDate = reader["ExpiryDate"] == DBNull.Value ? null : Convert.ToDateTime(reader["ExpiryDate"]);
                    bool isExpired = expiryDate.HasValue && expiryDate.Value < DateTime.Now.Date;

                    receipt.Lines.Add(new ReceiptLineInfo
                    {
                        StockBatchId = Convert.ToInt32(reader["StockBatchId"]),
                        ProductName = Convert.ToString(reader["ProductName"]) ?? string.Empty,
                        QuantityReceived = Convert.ToInt32(reader["QuantityReceived"]),
                        QuantityRemaining = Convert.ToInt32(reader["QuantityRemaining"]),
                        UnitCost = Convert.ToDecimal(reader["UnitCost"]),
                        ExpiryDate = expiryDate?.ToString("yyyy-MM-dd"),
                        IsExpired = isExpired
                    });
                }
            }

            return Ok(receipt);
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }
}
