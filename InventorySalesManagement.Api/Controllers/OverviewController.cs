using System.Data;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

[ApiController]
[Route("api/overview")]
[Authorize]
public class OverviewController : ControllerBase
{
    private static readonly TimeSpan ReadCacheTtl = TimeSpan.FromSeconds(10);
    private readonly IConfiguration configuration;
    private readonly IDataCacheService cacheService;
    private readonly ILogger<OverviewController> logger;

    public OverviewController(
        IConfiguration configuration,
        IDataCacheService cacheService,
        ILogger<OverviewController> logger)
    {
        this.configuration = configuration;
        this.cacheService = cacheService;
        this.logger = logger;
    }

    private static async Task<List<Dictionary<string, object?>>> ReadRowsAsync(SqlDataReader reader)
    {
        List<Dictionary<string, object?>> rows = new List<Dictionary<string, object?>>();
        while (await reader.ReadAsync())
        {
            Dictionary<string, object?> row = new Dictionary<string, object?>();
            for (int i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = await reader.IsDBNullAsync(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        try
        {
            object payload = await cacheService.GetOrCreateAsync("overview:dashboard", ReadCacheTtl, async () =>
            {
                using SqlConnection connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
                await connection.OpenAsync();
                using SqlCommand summary = Database.Procedure(connection, "dbo.usp_Dashboard_Summary");
                List<Dictionary<string, object?>> today;
                using (SqlDataReader reader = await summary.ExecuteReaderAsync())
                {
                    today = await ReadRowsAsync(reader);
                }

                using SqlCommand alerts = Database.Procedure(connection, "dbo.usp_Dashboard_Alerts");
                alerts.Parameters.Add("@NearExpiryDays", SqlDbType.Int).Value = 7;
                using SqlDataReader alertsReader = await alerts.ExecuteReaderAsync();
                var low = await ReadRowsAsync(alertsReader);
                await alertsReader.NextResultAsync();
                var near = await ReadRowsAsync(alertsReader);
                await alertsReader.NextResultAsync();
                var expired = await ReadRowsAsync(alertsReader);
                return (object)new { today, low, near, expired };
            });

            return Ok(payload);
        }
        catch (SqlException ex)
        {
            logger.LogError(ex, "Database error loading dashboard overview.");
            return StatusCode(500, new { message = "Could not load dashboard summary right now." });
        }
    }

    [HttpGet("financial")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Financial()
    {
        try
        {
            var rows = await cacheService.GetOrCreateAsync("overview:financial", ReadCacheTtl, async () =>
            {
                using SqlConnection connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
                await connection.OpenAsync();
                using SqlCommand command = Database.Procedure(connection, "dbo.usp_Dashboard_FinancialSummary");
                using SqlDataReader reader = await command.ExecuteReaderAsync();
                return await ReadRowsAsync(reader);
            });
            return Ok(rows);
        }
        catch (SqlException ex)
        {
            logger.LogError(ex, "Database error loading financial overview.");
            return StatusCode(500, new { message = "Could not load financial overview right now." });
        }
    }

    [HttpGet("sales-report")]
    public async Task<IActionResult> SalesReport(DateTime? from, DateTime? to)
    {
        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
            return BadRequest(new { message = "Start date must not be after end date." });

        string cacheKey = $"overview:sales-report:{from?.Date:yyyy-MM-dd}:{to?.Date:yyyy-MM-dd}";
        try
        {
            object payload = await cacheService.GetOrCreateAsync(cacheKey, ReadCacheTtl, async () =>
            {
                using SqlConnection connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
                await connection.OpenAsync();
                using SqlCommand command = Database.Procedure(connection, "dbo.usp_Report_Sales");
                command.Parameters.Add("@FromDate", SqlDbType.Date).Value = (object?)from?.Date ?? DBNull.Value;
                command.Parameters.Add("@ToDate", SqlDbType.Date).Value = (object?)to?.Date ?? DBNull.Value;
                using SqlDataReader reader = await command.ExecuteReaderAsync();
                var days = await ReadRowsAsync(reader);
                await reader.NextResultAsync();
                var products = await ReadRowsAsync(reader);
                return (object)new { days, products };
            });

            return Ok(payload);
        }
        catch (SqlException ex)
        {
            logger.LogError(ex, "Database error loading sales report.");
            return StatusCode(500, new { message = "Could not load sales report right now." });
        }
    }

    [HttpGet("inventory-report")]
    public async Task<IActionResult> InventoryReport()
    {
        try
        {
            var rows = await cacheService.GetOrCreateAsync("overview:inventory-report", ReadCacheTtl, async () =>
            {
                using SqlConnection connection = new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
                await connection.OpenAsync();
                using SqlCommand command = Database.Procedure(connection, "dbo.usp_Report_Inventory");
                using SqlDataReader reader = await command.ExecuteReaderAsync();
                return await ReadRowsAsync(reader);
            });
            return Ok(rows);
        }
        catch (SqlException ex)
        {
            logger.LogError(ex, "Database error loading inventory report.");
            return StatusCode(500, new { message = "Could not load inventory report right now." });
        }
    }
}
