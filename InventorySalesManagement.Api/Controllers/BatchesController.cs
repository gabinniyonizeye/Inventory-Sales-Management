using System.Data;
using System.Security.Claims;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

// Stock batch view: see all received batches with inventory tracking.
// Administrator only.
[ApiController]
[Route("api/batches")]
[Authorize]
public class BatchesController : ControllerBase
{
    private readonly IConfiguration configuration;
    private readonly IDataCacheService cacheService;

    public BatchesController(IConfiguration configuration, IDataCacheService cacheService)
    {
        this.configuration = configuration;
        this.cacheService = cacheService;
    }

    // GET /api/batches
    // Complete stock batch view: all batches with product, supplier, receipt, quantities and expiry status
    [HttpGet]
    public IActionResult GetAll()
    {
        List<BatchInfo> batches = new List<BatchInfo>();

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.StockBatch_GetAll");

            using SqlDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                DateTime? expiryDate = reader["ExpiryDate"] == DBNull.Value ? null : Convert.ToDateTime(reader["ExpiryDate"]);
                bool isExpired = expiryDate.HasValue && expiryDate.Value < DateTime.Now.Date;

                batches.Add(new BatchInfo
                {
                    StockBatchId = Convert.ToInt32(reader["StockBatchId"]),
                    ProductName = Convert.ToString(reader["ProductName"]) ?? string.Empty,
                    SupplierName = Convert.ToString(reader["SupplierName"]) ?? string.Empty,
                    StockReceiptId = Convert.ToInt32(reader["StockReceiptId"]),
                    QuantityReceived = Convert.ToInt32(reader["QuantityReceived"]),
                    QuantityRemaining = Convert.ToInt32(reader["QuantityRemaining"]),
                    UnitCost = User.IsInRole("Administrator") ? Convert.ToDecimal(reader["UnitCost"]) : null,
                    ExpiryDate = expiryDate?.ToString("yyyy-MM-dd"),
                    IsExpired = isExpired,
                    IsNearExpiry = expiryDate.HasValue && !isExpired && expiryDate.Value.Date <= DateTime.Today.AddDays(7),
                    IsCancelled = Convert.ToBoolean(reader["IsCancelled"]),
                    CancelledAt = reader["CancelledAt"] == DBNull.Value ? null : Convert.ToDateTime(reader["CancelledAt"]),
                    CancelledByName = reader["CancelledByName"] == DBNull.Value ? null : Convert.ToString(reader["CancelledByName"]),
                    CancellationReason = reader["CancellationReason"] == DBNull.Value ? null : Convert.ToString(reader["CancellationReason"])
                });
            }

            return Ok(batches);
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }

    // Only untouched batches can be cancelled; SQL retains the history and adjusts stock.
    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = "Administrator")]
    public IActionResult Cancel(int id, CancelRecordRequest request)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid batch ID." });
        string reason = request.Reason?.Trim() ?? "";
        if (reason.Length == 0 || reason.Length > 250)
            return BadRequest(new { message = "Enter a reason between 1 and 250 characters." });
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
            return Unauthorized(new { message = "Please sign in again." });

        try
        {
            using SqlConnection connection = new Database(configuration).OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.usp_CancelStockBatch");
            command.Parameters.Add("@StockBatchId", SqlDbType.Int).Value = id;
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            command.Parameters.Add("@Reason", SqlDbType.NVarChar, 250).Value = reason;
            command.ExecuteNonQuery();
            cacheService.InvalidateAll();
            return Ok(new { message = "Batch cancelled and its stock removed." });
        }
        catch (SqlException ex) when (ex.Number == 50020) { return NotFound(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number == 50021 || ex.Number == 50025) { return Conflict(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number == 50022) { return BadRequest(new { message = ex.Message }); }
        catch (SqlException ex) when (ex.Number == 50023) { return StatusCode(403, new { message = ex.Message }); }
        catch (SqlException) { return StatusCode(500, new { message = "The batch could not be cancelled." }); }
    }
}
