using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using InventorySalesManagement.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;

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
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _cache;
    private readonly ILogger<UsersController> _logger;

    public UsersController(IConfiguration configuration, IMemoryCache cache, ILogger<UsersController> logger)
    {
        _configuration = configuration;
        _cache = cache;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult List()
    {
        try
        {
            using SqlConnection connection = new Database(_configuration).OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.User_GetAllWithMfa");
            using SqlDataReader reader = command.ExecuteReader();
            List<object> users = new List<object>();
            while (reader.Read())
            {
                users.Add(new
                {
                    userId = (int)reader["UserId"],
                    fullName = (string)reader["FullName"],
                    userName = (string)reader["UserName"],
                    role = (string)reader["Role"],
                    isActive = (bool)reader["IsActive"],
                    totpEnabled = (bool)reader["TotpEnabled"]
                });
            }
            return Ok(users);
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error listing users.");
            return StatusCode(500, new { message = "Could not load users. Please try again." });
        }
    }

    [HttpPost]
    public IActionResult Create(CreateUserRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.UserName) ||
            (request.Role != "Administrator" && request.Role != "Sales Staff"))
            return BadRequest(new { message = "Enter a name, username and valid role." });

        string hash = new PasswordHasher<object>().HashPassword(new object(), request.Password);
        try
        {
            using SqlConnection connection = new Database(_configuration).OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.User_Create");
            command.Parameters.Add("@FullName", SqlDbType.NVarChar, 150).Value = request.FullName.Trim();
            command.Parameters.Add("@UserName", SqlDbType.NVarChar, 100).Value = request.UserName.Trim();
            command.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 500).Value = hash;
            command.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = request.Role;
            command.ExecuteNonQuery();
            return StatusCode(201, new { message = "User created." });
        }
        catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
        {
            return Conflict(new { message = "Username already exists." });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error creating user.");
            return StatusCode(500, new { message = "The user could not be created. Please try again." });
        }
    }

    [HttpPut("{id:int}")]
    public IActionResult Update(int id, EditUserRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) ||
            (request.Role != "Administrator" && request.Role != "Sales Staff"))
            return BadRequest(new { message = "Enter a name and valid role." });

        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString() &&
            (!request.IsActive || request.Role != "Administrator"))
            return BadRequest(new { message = "You cannot remove your own administrator access." });

        try
        {
            using SqlConnection connection = new Database(_configuration).OpenConnection();
            using (SqlCommand get = Database.Procedure(connection, "dbo.User_GetById"))
            {
                get.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
                using SqlDataReader reader = get.ExecuteReader();
                if (!reader.Read()) return NotFound(new { message = "User not found." });
            }
            using SqlCommand command = Database.Procedure(connection, "dbo.User_Update");
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
            command.Parameters.Add("@FullName", SqlDbType.NVarChar, 150).Value = request.FullName.Trim();
            command.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = request.Role;
            command.Parameters.Add("@IsActive", SqlDbType.Bit).Value = request.IsActive;
            command.ExecuteNonQuery();
            _cache.Remove($"user-auth:{id}");
            return NoContent();
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error updating UserId={UserId}", id);
            return StatusCode(500, new { message = "The user could not be updated. Please try again." });
        }
    }

    [HttpPost("{id:int}/reset-mfa")]
    public IActionResult ResetMfa(int id)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid user ID." });

        try
        {
            using SqlConnection connection = new Database(_configuration).OpenConnection();
            using (SqlCommand get = Database.Procedure(connection, "dbo.User_GetById"))
            {
                get.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
                using SqlDataReader reader = get.ExecuteReader();
                if (!reader.Read()) return NotFound(new { message = "User not found." });
            }

            using SqlCommand resetCmd = Database.Procedure(connection, "dbo.User_ResetTotp");
            resetCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
            resetCmd.ExecuteNonQuery();
            _cache.Remove($"user-auth:{id}");

            _logger.LogInformation("Administrator UserId={AdminId} reset TOTP MFA for UserId={TargetUserId}",
                User.FindFirstValue(ClaimTypes.NameIdentifier), id);
            return Ok(new { message = "Authenticator MFA reset. The user will enroll a new authenticator on next sign-in." });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error resetting MFA for UserId={UserId}", id);
            return StatusCode(500, new { message = "Could not reset authenticator MFA." });
        }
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
            using SqlConnection connection = new Database(_configuration).OpenConnection();
            using SqlCommand command = new SqlCommand("DELETE FROM dbo.Users WHERE UserId = @UserId", connection);
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
            if (command.ExecuteNonQuery() == 0) return NotFound(new { message = "User not found." });
            _cache.Remove($"user-auth:{id}");
            return Ok(new { message = "User deleted." });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return Conflict(new { message = "This user is linked to existing records and cannot be deleted. You can deactivate the account instead." });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error deleting UserId={UserId}", id);
            return StatusCode(500, new { message = "The user could not be deleted. Please try again." });
        }
    }
}
