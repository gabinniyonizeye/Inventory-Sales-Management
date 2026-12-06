using System.Data;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Models;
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

    public BatchesController(IConfiguration configuration)
    {
        this.configuration = configuration;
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
                    IsNearExpiry = expiryDate.HasValue && !isExpired && expiryDate.Value.Date <= DateTime.Today.AddDays(7)
                });
            }

            return Ok(batches);
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }
}
