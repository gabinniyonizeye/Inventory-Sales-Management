using System.Data;
using System.Security.Claims;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IConfiguration configuration;

    public AuthController(IConfiguration configuration)
    {
        this.configuration = configuration;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UserName))
            return BadRequest(new { message = "Username is required." });

        // The username is sent as a parameter to the stored procedure.
        Database database = new Database(configuration);
        using SqlConnection connection = database.OpenConnection();
        using SqlCommand command = Database.Procedure(connection, "dbo.User_GetByUsername");
        command.Parameters.Add("@UserName", SqlDbType.NVarChar, 100).Value = request.UserName.Trim();
        using SqlDataReader reader = command.ExecuteReader();
        if (!reader.Read()) return Unauthorized(new { message = "Invalid username or password." });

        int id = (int)reader["UserId"];
        string name = (string)reader["FullName"];
        string role = (string)reader["Role"];
        string hash = (string)reader["PasswordHash"];
        bool active = (bool)reader["IsActive"];

        // Compare the entered password to the stored hash.
        PasswordHasher<object> hasher = new PasswordHasher<object>();
        var result = hasher.VerifyHashedPassword(new object(), hash, request.Password);
        if (!active || result == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "Invalid username or password." });

        List<Claim> claims = new List<Claim>();
        claims.Add(new Claim(ClaimTypes.NameIdentifier, id.ToString()));
        claims.Add(new Claim(ClaimTypes.Name, name));
        claims.Add(new Claim(ClaimTypes.Role, role));
        ClaimsIdentity identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        return Ok(new { userId = id, fullName = name, role });
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(new
        {
            userId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            fullName = User.Identity?.Name,
            role = User.FindFirstValue(ClaimTypes.Role)
        });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Ok(new { message = "Signed out." });
    }
}
