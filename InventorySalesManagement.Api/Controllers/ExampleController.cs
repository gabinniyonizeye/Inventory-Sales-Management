using InventorySalesManagement.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

// A small example for learning how an endpoint talks to SQL Server.
[ApiController]
[Route("api/example")]
[Authorize]
public class ExampleController : ControllerBase
{
    private readonly IConfiguration configuration;

    public ExampleController(IConfiguration configuration)
    {
        this.configuration = configuration;
    }

    [HttpGet("database")]
    public IActionResult DatabaseName()
    {
        Database database = new Database(configuration);
        using SqlConnection connection = database.OpenConnection();
        using SqlCommand command = new SqlCommand("SELECT DB_NAME()", connection);
        string? name = Convert.ToString(command.ExecuteScalar());
        return Ok(new { database = name });
    }

    // This demonstrates server-side role protection.
    [HttpGet("admin")]
    [Authorize(Roles = "Administrator")]
    public IActionResult AdministratorExample()
    {
        return Ok(new { message = "Administrator access confirmed." });
    }
}
