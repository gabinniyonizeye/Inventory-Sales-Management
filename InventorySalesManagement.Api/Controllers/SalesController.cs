using System.Data;
using System.Security.Claims;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

public class CancelRecordRequest
{
    public string Reason { get; set; } = "";
}

// Sales feature: record a sale, list past sales and show one sale.
// Both roles (Administrator and Sales Staff) may use it, so [Authorize] has no role.
[ApiController]
[Route("api/sales")]
[Authorize]
public class SalesController : ControllerBase
{
    private readonly IConfiguration configuration;
    private readonly IDataCacheService cacheService;

    public SalesController(IConfiguration configuration, IDataCacheService cacheService)
    {
        this.configuration = configuration;
        this.cacheService = cacheService;
    }

    // GET /api/sales/products?branchId=1
    // Products that can be sold now: active and with available (non-expired) stock.
    [HttpGet("products")]
    public async Task<IActionResult> Products([FromQuery] int? branchId = null)
    {
        List<object> products = new List<object>();

        using SqlConnection connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
        await connection.OpenAsync();
        using SqlCommand command = Database.Procedure(connection, "dbo.Product_GetAll");
        command.Parameters.Add("@BranchId", SqlDbType.Int).Value = branchId.HasValue ? branchId.Value : DBNull.Value;
        using SqlDataReader reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            bool active = (bool)reader["IsActive"];
            int available = Convert.ToInt32(reader["AvailableQuantity"]);
            if (!active || available <= 0) continue;

            products.Add(new
            {
                productId = Convert.ToInt32(reader["ProductId"]),
                productName = Convert.ToString(reader["ProductName"]),
                unit = Convert.ToString(reader["Unit"]),
                sellingPrice = Convert.ToDecimal(reader["SellingPrice"]),
                availableQuantity = available
            });
        }
        return Ok(products);
    }

    // POST /api/sales
    // Saves the sale, its lines and the batch deductions in ONE database transaction.
    [HttpPost]
    public IActionResult Create(CreateSaleRequest request)
    {
        // 1. Check the request before using the database.
        if (request.Items == null || request.Items.Count == 0)
            return BadRequest(new { message = "Add at least one product to the sale." });
        if (request.Items.Count > 100)
            return BadRequest(new { message = "A sale can have at most 100 lines." });
        foreach (SaleItemRequest item in request.Items)
        {
            if (item == null)
                return BadRequest(new { message = "Every sale line must contain a product and quantity." });
            if (item.ProductId <= 0)
                return BadRequest(new { message = "Choose a valid product for every line." });
            if (item.Quantity <= 0)
                return BadRequest(new { message = "Quantities must be greater than zero." });
            if (item.Quantity > 100000)
                return BadRequest(new { message = "A quantity is too large." });
        }

        // 2. Find who is selling (saved in the login cookie).
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
            return Unauthorized(new { message = "Please sign in again." });

        // 3. Put the lines in a table that matches the SQL type dbo.SaleItemList.
        DataTable lines = new DataTable();
        lines.Columns.Add("ProductId", typeof(int));
        lines.Columns.Add("Quantity", typeof(int));
        foreach (SaleItemRequest item in request.Items)
        {
            lines.Rows.Add(item.ProductId, item.Quantity);
        }

        try
        {
            // 4. The stored procedure checks products and stock, then saves everything or nothing.
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.usp_CreateSale");
            command.Parameters.Add("@SoldByUserId", SqlDbType.Int).Value = userId;
            SqlParameter items = command.Parameters.Add("@Items", SqlDbType.Structured);
            items.TypeName = "dbo.SaleItemList";
            items.Value = lines;
            SqlParameter saleId = command.Parameters.Add("@SaleId", SqlDbType.Int);
            saleId.Direction = ParameterDirection.Output;
            command.Parameters.Add("@BranchId", SqlDbType.Int).Value = request.BranchId.HasValue ? request.BranchId.Value : DBNull.Value;
            command.ExecuteNonQuery();

            int newSaleId = (int)saleId.Value;
            cacheService.InvalidateAll();
            return CreatedAtAction(nameof(Details), new { id = newSaleId },
                new { saleId = newSaleId, message = "Sale #" + newSaleId + " was recorded." });
        }
        catch (SqlException ex) when (ex.Number == 50001)
        {
            // 50001 is the number the procedure uses for business rules
            // (inactive product, expired or insufficient stock...). Its text is safe to show.
            return BadRequest(new { message = ex.Message });
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The sale could not be saved. Please try again." });
        }
    }

    // Cancel a sale and restore its allocated stock in one database transaction.
    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = "Administrator")]
    public IActionResult Cancel(int id, CancelRecordRequest request)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid sale ID." });
        string reason = request.Reason?.Trim() ?? "";
        if (reason.Length == 0 || reason.Length > 250)
            return BadRequest(new { message = "Enter a reason between 1 and 250 characters." });
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
            return Unauthorized(new { message = "Please sign in again." });

        try
        {
            using SqlConnection connection = new Database(configuration).OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.usp_CancelSale");
            command.Parameters.Add("@SaleId", SqlDbType.Int).Value = id;
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            command.Parameters.Add("@Reason", SqlDbType.NVarChar, 250).Value = reason;
            command.ExecuteNonQuery();
            cacheService.InvalidateAll();
            return Ok(new { message = "Sale cancelled and stock restored." });
        }
        catch (SqlException ex) when (ex.Number == 50020) { return NotFound(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number == 50021 || ex.Number == 50024) { return Conflict(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number == 50022) { return BadRequest(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number == 50023) { return StatusCode(403, new { message = ex.Message }); }
        catch (SqlException) { return StatusCode(500, new { message = "The sale could not be cancelled." }); }
    }

    // GET /api/sales?from=2026-12-01&to=2026-12-04
    // Sales history, newest first. Both dates are optional.
    [HttpGet]
    public async Task<IActionResult> History(DateTime? from, DateTime? to)
    {
        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
            return BadRequest(new { message = "The 'from' date cannot be after the 'to' date." });

        List<object> sales = new List<object>();

        using SqlConnection connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
        await connection.OpenAsync();
        using SqlCommand command = Database.Procedure(connection, "dbo.usp_Sale_GetAll");
        command.Parameters.Add("@FromDate", SqlDbType.Date).Value = from.HasValue ? (object)from.Value.Date : DBNull.Value;
        command.Parameters.Add("@ToDate", SqlDbType.Date).Value = to.HasValue ? (object)to.Value.Date : DBNull.Value;
        using SqlDataReader reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            sales.Add(new
            {
                saleId = Convert.ToInt32(reader["SaleId"]),
                saleDate = (DateTime)reader["SaleDate"],
                soldBy = Convert.ToString(reader["SoldBy"]),
                totalAmount = Convert.ToDecimal(reader["TotalAmount"]),
                itemCount = Convert.ToInt32(reader["ItemCount"]),
                isCancelled = Convert.ToBoolean(reader["IsCancelled"]),
                cancelledAt = reader["CancelledAt"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["CancelledAt"]),
                cancelledByName = reader["CancelledByName"] == DBNull.Value ? null : Convert.ToString(reader["CancelledByName"]),
                cancellationReason = reader["CancellationReason"] == DBNull.Value ? null : Convert.ToString(reader["CancellationReason"])
            });
        }
        return Ok(sales);
    }

    // GET /api/sales/12
    // One sale with its lines and the batches that were used for each line.
    [HttpGet("{id:int}")]
    public IActionResult Details(int id)
    {
        Database database = new Database(configuration);
        using SqlConnection connection = database.OpenConnection();
        using SqlCommand command = Database.Procedure(connection, "dbo.usp_Sale_GetDetails");
        command.Parameters.Add("@SaleId", SqlDbType.Int).Value = id;
        using SqlDataReader reader = command.ExecuteReader();

        // First result: the sale itself.
        if (!reader.Read()) return NotFound(new { message = "Sale not found." });
        int saleId = Convert.ToInt32(reader["SaleId"]);
        DateTime saleDate = (DateTime)reader["SaleDate"];
        string? soldBy = Convert.ToString(reader["SoldBy"]);
        decimal totalAmount = Convert.ToDecimal(reader["TotalAmount"]);

        // Second result: one row per (line, batch). Rows of the same line are grouped together.
        reader.NextResult();
        List<SaleLineInfo> items = new List<SaleLineInfo>();
        Dictionary<int, SaleLineInfo> linesById = new Dictionary<int, SaleLineInfo>();
        while (reader.Read())
        {
            int saleItemId = Convert.ToInt32(reader["SaleItemId"]);
            if (!linesById.TryGetValue(saleItemId, out SaleLineInfo? line))
            {
                line = new SaleLineInfo();
                line.SaleItemId = saleItemId;
                line.ProductName = Convert.ToString(reader["ProductName"]) ?? "";
                line.Quantity = Convert.ToInt32(reader["Quantity"]);
                line.UnitPrice = Convert.ToDecimal(reader["UnitPrice"]);
                line.LineTotal = Convert.ToDecimal(reader["LineTotal"]);
                linesById[saleItemId] = line;
                items.Add(line);
            }

            if (reader["StockBatchId"] != DBNull.Value)
            {
                SaleBatchInfo batch = new SaleBatchInfo();
                batch.StockBatchId = Convert.ToInt32(reader["StockBatchId"]);
                batch.QuantityUsed = Convert.ToInt32(reader["QuantityUsed"]);
                if (reader["ExpiryDate"] != DBNull.Value)
                    batch.ExpiryDate = ((DateTime)reader["ExpiryDate"]).ToString("yyyy-MM-dd");
                line.Batches.Add(batch);
            }
        }

        return Ok(new { saleId, saleDate, soldBy, totalAmount, items });
    }
}
