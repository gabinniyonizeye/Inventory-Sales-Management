using System.Data;
using InventorySalesManagement.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

[ApiController]
[Route("api/overview")]
[Authorize]
public class OverviewController : ControllerBase
{
    private readonly IConfiguration configuration;
    public OverviewController(IConfiguration configuration) { this.configuration = configuration; }

    // Each SQL result row becomes an object with the same column names.
    private static List<Dictionary<string, object?>> ReadRows(SqlDataReader reader)
    {
        List<Dictionary<string, object?>> rows = new List<Dictionary<string, object?>>();
        while (reader.Read())
        {
            Dictionary<string, object?> row = new Dictionary<string, object?>();
            for (int i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }

    [HttpGet("dashboard")]
    public IActionResult Dashboard()
    {
        Database db = new Database(configuration);
        using SqlConnection connection = db.OpenConnection();
        using SqlCommand summary = Database.Procedure(connection, "dbo.usp_Dashboard_Summary");
        using SqlDataReader reader = summary.ExecuteReader();
        var today = ReadRows(reader);
        reader.Close();
        using SqlCommand alerts = Database.Procedure(connection, "dbo.usp_Dashboard_Alerts");
        alerts.Parameters.Add("@NearExpiryDays", SqlDbType.Int).Value = 7;
        using SqlDataReader alertsReader = alerts.ExecuteReader();
        var low = ReadRows(alertsReader);
        alertsReader.NextResult(); var near = ReadRows(alertsReader);
        alertsReader.NextResult(); var expired = ReadRows(alertsReader);
        return Ok(new { today, low, near, expired });
    }

    [HttpGet("financial")]
    [Authorize(Roles = "Administrator")]
    public IActionResult Financial()
    {
        Database db = new Database(configuration);
        using SqlConnection connection = db.OpenConnection();
        using SqlCommand command = Database.Procedure(connection, "dbo.usp_Dashboard_FinancialSummary");
        using SqlDataReader reader = command.ExecuteReader();
        return Ok(ReadRows(reader));
    }

    [HttpGet("sales-report")]
    public IActionResult SalesReport(DateTime? from, DateTime? to)
    {
        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date) return BadRequest(new { message = "Start date must not be after end date." });
        Database db = new Database(configuration);
        using SqlConnection connection = db.OpenConnection();
        using SqlCommand command = Database.Procedure(connection, "dbo.usp_Report_Sales");
        command.Parameters.Add("@FromDate", SqlDbType.Date).Value = (object?)from?.Date ?? DBNull.Value;
        command.Parameters.Add("@ToDate", SqlDbType.Date).Value = (object?)to?.Date ?? DBNull.Value;
        using SqlDataReader reader = command.ExecuteReader();
        var days = ReadRows(reader); reader.NextResult(); var products = ReadRows(reader);
        return Ok(new { days, products });
    }

    [HttpGet("inventory-report")]
    public IActionResult InventoryReport()
    {
        Database db = new Database(configuration);
        using SqlConnection connection = db.OpenConnection();
        using SqlCommand command = Database.Procedure(connection, "dbo.usp_Report_Inventory");
        using SqlDataReader reader = command.ExecuteReader();
        return Ok(ReadRows(reader));
    }
}
