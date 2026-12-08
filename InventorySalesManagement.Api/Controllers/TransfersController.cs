using System.Data;
using System.Security.Claims;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

[ApiController]
[Route("api/transfers")]
[Authorize]
public class TransfersController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IDataCacheService _cacheService;
    private readonly ILogger<TransfersController> _logger;

    public TransfersController(
        IConfiguration configuration,
        IDataCacheService cacheService,
        ILogger<TransfersController> logger)
    {
        _configuration = configuration;
        _cacheService = cacheService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? branchId = null)
    {
        try
        {
            var transfers = new List<object>();
            using var connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection"));
            await connection.OpenAsync();
            using var cmd = Database.Procedure(connection, "dbo.Transfer_GetAll");
            cmd.Parameters.Add("@BranchId", SqlDbType.Int).Value = branchId.HasValue ? branchId.Value : DBNull.Value;

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                transfers.Add(new
                {
                    stockTransferId = Convert.ToInt32(reader["StockTransferId"]),
                    transferNumber = Convert.ToString(reader["TransferNumber"]) ?? "",
                    fromBranchId = Convert.ToInt32(reader["FromBranchId"]),
                    fromBranchCode = Convert.ToString(reader["FromBranchCode"]) ?? "",
                    fromBranchName = Convert.ToString(reader["FromBranchName"]) ?? "",
                    toBranchId = Convert.ToInt32(reader["ToBranchId"]),
                    toBranchCode = Convert.ToString(reader["ToBranchCode"]) ?? "",
                    toBranchName = Convert.ToString(reader["ToBranchName"]) ?? "",
                    productName = Convert.ToString(reader["ProductName"]) ?? "",
                    quantity = Convert.ToInt32(reader["TotalQuantity"]),
                    status = Convert.ToString(reader["Status"]) ?? "",
                    notes = reader["Notes"] == DBNull.Value ? null : Convert.ToString(reader["Notes"]),
                    createdByName = Convert.ToString(reader["CreatedByName"]) ?? "",
                    createdAt = Convert.ToDateTime(reader["CreatedAt"]),
                    completedAt = reader["CompletedAt"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["CompletedAt"])
                });
            }

            return Ok(transfers);
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error listing stock transfers.");
            return StatusCode(500, new { message = "Could not load stock transfers." });
        }
    }

    [HttpPost]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Create([FromBody] CreateTransferRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "Enter valid source branch, destination branch, product, and quantity." });

        if (request.FromBranchId == request.ToBranchId)
            return BadRequest(new { message = "Source and destination branches must be different." });

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
            return Unauthorized(new { message = "Please sign in again." });

        try
        {
            using var connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection"));
            await connection.OpenAsync();
            using var cmd = Database.Procedure(connection, "dbo.usp_TransferStock");
            cmd.Parameters.Add("@FromBranchId", SqlDbType.Int).Value = request.FromBranchId;
            cmd.Parameters.Add("@ToBranchId", SqlDbType.Int).Value = request.ToBranchId;
            cmd.Parameters.Add("@ProductId", SqlDbType.Int).Value = request.ProductId;
            cmd.Parameters.Add("@Quantity", SqlDbType.Int).Value = request.Quantity;
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@Notes", SqlDbType.NVarChar, 300).Value =
                string.IsNullOrWhiteSpace(request.Notes) ? DBNull.Value : request.Notes.Trim();

            var outId = cmd.Parameters.Add("@TransferId", SqlDbType.Int);
            outId.Direction = ParameterDirection.Output;
            var outNum = cmd.Parameters.Add("@TransferNumber", SqlDbType.NVarChar, 40);
            outNum.Direction = ParameterDirection.Output;

            await cmd.ExecuteNonQueryAsync();
            _cacheService.InvalidateAll();

            int transferId = Convert.ToInt32(outId.Value);
            string transferNumber = Convert.ToString(outNum.Value) ?? "";
            _logger.LogInformation("Admin UserId={UserId} transferred Qty={Qty} of ProductId={ProductId} from Branch={From} to Branch={To} ({TransferNumber})",
                userId, request.Quantity, request.ProductId, request.FromBranchId, request.ToBranchId, transferNumber);

            return StatusCode(201, new
            {
                transferId,
                transferNumber,
                message = $"Transfer {transferNumber} completed successfully."
            });
        }
        catch (SqlException ex) when (ex.Number == 50030)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (SqlException ex) when (ex.Number == 50026)
        {
            return Conflict(new { message = "Stock is busy; please try again." });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error executing stock transfer.");
            return StatusCode(500, new { message = "Could not complete stock transfer." });
        }
    }
}
