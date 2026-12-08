using System.Data;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

[ApiController]
[Route("api/branches")]
[Authorize]
public class BranchesController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IDataCacheService _cacheService;
    private readonly ILogger<BranchesController> _logger;

    public BranchesController(
        IConfiguration configuration,
        IDataCacheService cacheService,
        ILogger<BranchesController> logger)
    {
        _configuration = configuration;
        _cacheService = cacheService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> List()
    {
        bool isAdmin = User.IsInRole("Administrator");
        string cacheKey = isAdmin ? "branches:all:admin" : "branches:all:staff";

        try
        {
            var rows = await _cacheService.GetOrCreateAsync(cacheKey, TimeSpan.FromSeconds(10), async () =>
            {
                var list = new List<object>();
                using var connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection"));
                await connection.OpenAsync();
                using var command = Database.Procedure(connection, "dbo.Branch_GetAll");
                using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    list.Add(new
                    {
                        branchId = Convert.ToInt32(reader["BranchId"]),
                        branchCode = Convert.ToString(reader["BranchCode"]) ?? "",
                        branchName = Convert.ToString(reader["BranchName"]) ?? "",
                        country = Convert.ToString(reader["Country"]) ?? "",
                        city = Convert.ToString(reader["City"]) ?? "",
                        address = reader["Address"] == DBNull.Value ? null : Convert.ToString(reader["Address"]),
                        currencyCode = Convert.ToString(reader["CurrencyCode"]) ?? "RWF",
                        timeZoneId = Convert.ToString(reader["TimeZoneId"]) ?? "Africa/Kigali",
                        isWarehouse = Convert.ToBoolean(reader["IsWarehouse"]),
                        isActive = Convert.ToBoolean(reader["IsActive"]),
                        availableUnits = Convert.ToInt64(reader["AvailableUnits"]),
                        activeBatches = Convert.ToInt32(reader["ActiveBatches"]),
                        stockValueCost = isAdmin ? Convert.ToDecimal(reader["StockValueCost"]) : (decimal?)null
                    });
                }
                return list;
            });

            return Ok(rows);
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error listing branches.");
            return StatusCode(500, new { message = "Could not load branches right now." });
        }
    }

    [HttpGet("{id:int}/inventory")]
    public async Task<IActionResult> BranchInventory(int id)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid branch ID." });

        try
        {
            var items = new List<object>();
            using var connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection"));
            await connection.OpenAsync();
            using var command = Database.Procedure(connection, "dbo.Branch_GetInventory");
            command.Parameters.Add("@BranchId", SqlDbType.Int).Value = id;
            using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                items.Add(new
                {
                    productId = Convert.ToInt32(reader["ProductId"]),
                    productName = Convert.ToString(reader["ProductName"]) ?? "",
                    categoryName = Convert.ToString(reader["CategoryName"]) ?? "",
                    unit = Convert.ToString(reader["Unit"]) ?? "",
                    sellingPrice = Convert.ToDecimal(reader["SellingPrice"]),
                    reorderLevel = Convert.ToInt32(reader["ReorderLevel"]),
                    availableQuantity = Convert.ToInt32(reader["AvailableQuantity"]),
                    expiredQuantity = Convert.ToInt32(reader["ExpiredQuantity"]),
                    nearestExpiryDate = reader["NearestExpiryDate"] == DBNull.Value
                        ? null
                        : Convert.ToDateTime(reader["NearestExpiryDate"]).ToString("yyyy-MM-dd")
                });
            }

            return Ok(items);
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error loading inventory for BranchId={BranchId}", id);
            return StatusCode(500, new { message = "Could not load branch inventory." });
        }
    }

    [HttpPost]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Create([FromBody] SaveBranchRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Enter valid branch details." });
        return await SaveBranchAsync(null, request);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Update(int id, [FromBody] SaveBranchRequest request)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid branch ID." });
        if (!ModelState.IsValid) return BadRequest(new { message = "Enter valid branch details." });
        return await SaveBranchAsync(id, request);
    }

    [HttpPut("{id:int}/toggle")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Toggle(int id)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid branch ID." });
        if (id == 1) return BadRequest(new { message = "The primary headquarters branch cannot be deactivated." });

        try
        {
            using var connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection"));
            await connection.OpenAsync();
            using var cmd = new SqlCommand("UPDATE dbo.Branches SET IsActive = ~IsActive WHERE BranchId = @Id", connection);
            cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;
            if (await cmd.ExecuteNonQueryAsync() == 0)
                return NotFound(new { message = "Branch not found." });

            _cacheService.InvalidateAll();
            return Ok(new { message = "Branch status updated." });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error toggling BranchId={BranchId}", id);
            return StatusCode(500, new { message = "Could not update branch status." });
        }
    }

    private async Task<IActionResult> SaveBranchAsync(int? branchId, SaveBranchRequest request)
    {
        try
        {
            using var connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection"));
            await connection.OpenAsync();
            using var cmd = Database.Procedure(connection, "dbo.Branch_Save");
            cmd.Parameters.Add("@BranchId", SqlDbType.Int).Value = branchId.HasValue ? branchId.Value : DBNull.Value;
            cmd.Parameters.Add("@BranchCode", SqlDbType.NVarChar, 20).Value = request.BranchCode.Trim().ToUpperInvariant();
            cmd.Parameters.Add("@BranchName", SqlDbType.NVarChar, 150).Value = request.BranchName.Trim();
            cmd.Parameters.Add("@Country", SqlDbType.NVarChar, 80).Value = request.Country.Trim();
            cmd.Parameters.Add("@City", SqlDbType.NVarChar, 80).Value = request.City.Trim();
            cmd.Parameters.Add("@Address", SqlDbType.NVarChar, 250).Value = string.IsNullOrWhiteSpace(request.Address) ? DBNull.Value : request.Address.Trim();
            cmd.Parameters.Add("@CurrencyCode", SqlDbType.NVarChar, 10).Value = request.CurrencyCode.Trim().ToUpperInvariant();
            cmd.Parameters.Add("@TimeZoneId", SqlDbType.NVarChar, 80).Value = request.TimeZoneId.Trim();
            cmd.Parameters.Add("@IsWarehouse", SqlDbType.Bit).Value = request.IsWarehouse;
            cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = request.IsActive;
            var outId = cmd.Parameters.Add("@SavedBranchId", SqlDbType.Int);
            outId.Direction = ParameterDirection.Output;

            await cmd.ExecuteNonQueryAsync();
            _cacheService.InvalidateAll();

            int savedId = Convert.ToInt32(outId.Value);
            return branchId.HasValue
                ? Ok(new { branchId = savedId, message = "Branch updated." })
                : StatusCode(201, new { branchId = savedId, message = "Branch created." });
        }
        catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
        {
            return Conflict(new { message = "A branch with this code already exists." });
        }
        catch (SqlException ex) when (ex.Number == 50031)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (SqlException ex) when (ex.Number == 50032)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error saving branch.");
            return StatusCode(500, new { message = "Could not save branch." });
        }
    }
}
