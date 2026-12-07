using System.Data;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using InventorySalesManagement.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

public class CreateUserRequest
{
    [Required, StringLength(150)] public string FullName { get; set; } = "";
    [Required, StringLength(100)] public string UserName { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 10)] public string Password { get; set; } = "";
    [Required] public string Role { get; set; } = "";
}
public class EditUserRequest
{
    [Required, StringLength(150)] public string FullName { get; set; } = "";
    [Required] public string Role { get; set; } = "";
    public bool IsActive { get; set; }
}

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Administrator")]
public class UsersController : ControllerBase
{
    private readonly IConfiguration configuration;
    public UsersController(IConfiguration configuration) { this.configuration = configuration; }

    [HttpGet]
    public IActionResult List()
    {
        using SqlConnection connection = new Database(configuration).OpenConnection();
        using SqlCommand command = Database.Procedure(connection, "dbo.User_GetAll");
        using SqlDataReader reader = command.ExecuteReader();
        List<object> users = new List<object>();
        while (reader.Read()) users.Add(new { userId = (int)reader["UserId"], fullName = (string)reader["FullName"], userName = (string)reader["UserName"], role = (string)reader["Role"], isActive = (bool)reader["IsActive"] });
        return Ok(users);
    }

    [HttpPost]
    public IActionResult Create(CreateUserRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.UserName) || (request.Role != "Administrator" && request.Role != "Sales Staff")) return BadRequest(new { message = "Enter a name, username and valid role." });
        string hash = new PasswordHasher<object>().HashPassword(new object(), request.Password);
        try
        {
            using SqlConnection connection = new Database(configuration).OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.User_Create");
            command.Parameters.Add("@FullName", SqlDbType.NVarChar, 150).Value = request.FullName.Trim();
            command.Parameters.Add("@UserName", SqlDbType.NVarChar, 100).Value = request.UserName.Trim();
            command.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 500).Value = hash;
            command.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = request.Role;
            command.ExecuteNonQuery();
            return StatusCode(201, new { message = "User created." });
        }
        catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return Conflict(new { message = "Username already exists." }); }
    }

    [HttpPut("{id:int}")]
    public IActionResult Update(int id, EditUserRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || (request.Role != "Administrator" && request.Role != "Sales Staff")) return BadRequest(new { message = "Enter a name and valid role." });
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString() && (!request.IsActive || request.Role != "Administrator")) return BadRequest(new { message = "You cannot remove your own administrator access." });
        using SqlConnection connection = new Database(configuration).OpenConnection();
        using (SqlCommand get = Database.Procedure(connection, "dbo.User_GetById"))
        {
            get.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
            using SqlDataReader reader = get.ExecuteReader();
            if (!reader.Read()) return NotFound();
        }
        using SqlCommand command = Database.Procedure(connection, "dbo.User_Update");
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
        command.Parameters.Add("@FullName", SqlDbType.NVarChar, 150).Value = request.FullName.Trim();
        command.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = request.Role;
        command.Parameters.Add("@IsActive", SqlDbType.Bit).Value = request.IsActive;
        command.ExecuteNonQuery();
        return NoContent();
    }

    // Existing sales, receipts and cancellation records protect their user via foreign keys.
    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid user ID." });
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString())
            return BadRequest(new { message = "You cannot delete your own account." });

        try
        {
            using SqlConnection connection = new Database(configuration).OpenConnection();
            using SqlCommand command = new SqlCommand("DELETE FROM dbo.Users WHERE UserId = @UserId", connection);
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
            if (command.ExecuteNonQuery() == 0) return NotFound(new { message = "User not found." });
            return Ok(new { message = "User deleted." });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return Conflict(new { message = "This user is linked to existing records and cannot be deleted. You can deactivate the account instead." });
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The user could not be deleted. Please try again." });
        }
    }
}
