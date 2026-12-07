using System.Data;
using System.Security.Claims;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Services;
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
    private const int LoginMaxAttemptsPerMinute = 10;
    private const int MfaMaxAttemptsPerFiveMinutes = 5;

    private readonly IConfiguration _configuration;
    private readonly ITotpService _totpService;
    private readonly IMfaChallengeService _challengeService;
    private readonly IRateLimitService _rateLimitService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IConfiguration configuration,
        ITotpService totpService,
        IMfaChallengeService challengeService,
        IRateLimitService rateLimitService,
        ILogger<AuthController> logger)
    {
        _configuration = configuration;
        _totpService = totpService;
        _challengeService = challengeService;
        _rateLimitService = rateLimitService;
        _logger = logger;
    }

    /// <summary>
    /// Step 1 of sign-in: verifies username and password, then issues an MFA challenge.
    /// Password alone never grants an authenticated session cookie.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.UserName))
            return BadRequest(new { message = "Username is required." });

        string trimmedUserName = request.UserName.Trim();
        string clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        string rateLimitKey = $"login:{clientIp}:{trimmedUserName.ToLowerInvariant()}";

        if (!_rateLimitService.TryAcquireRequest(rateLimitKey, LoginMaxAttemptsPerMinute, windowMinutes: 1))
        {
            Response.Headers.RetryAfter = "60";
            _logger.LogWarning("Login rate limit exceeded for User={UserName} ClientIp={ClientIp}", trimmedUserName, clientIp);
            return StatusCode(StatusCodes.Status429TooManyRequests,
                new { message = "Too many sign-in attempts. Please wait one minute and try again." });
        }

        // Ensure password-only login never leaves an old session active.
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        try
        {
            Database database = new Database(_configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.User_GetByUsername");
            command.Parameters.Add("@UserName", SqlDbType.NVarChar, 100).Value = trimmedUserName;
            using SqlDataReader reader = command.ExecuteReader();
            if (!reader.Read())
            {
                _logger.LogWarning("Failed login attempt for unknown User={UserName}", trimmedUserName);
                return Unauthorized(new { message = "Invalid username or password." });
            }

            int id = (int)reader["UserId"];
            string name = (string)reader["FullName"];
            string userName = (string)reader["UserName"];
            string role = (string)reader["Role"];
            string hash = (string)reader["PasswordHash"];
            bool active = (bool)reader["IsActive"];
            reader.Close();

            var hasher = new PasswordHasher<object>();
            var verification = hasher.VerifyHashedPassword(new object(), hash, request.Password);
            if (!active || verification == PasswordVerificationResult.Failed)
            {
                _logger.LogWarning("Failed password verification for UserId={UserId} Active={IsActive}", id, active);
                return Unauthorized(new { message = "Invalid username or password." });
            }

            MfaUserState? mfaState = ReadMfaState(connection, id);
            if (mfaState == null)
            {
                return Unauthorized(new { message = "Account is unavailable." });
            }

            if (mfaState.TotpEnabled && !string.IsNullOrWhiteSpace(mfaState.TotpSecret))
            {
                string challengeToken = _challengeService.CreateChallenge(id, userName, name, role, isEnrollment: false);
                return Ok(new
                {
                    mfaRequired = true,
                    mfaEnrolled = true,
                    challengeToken,
                    userName
                });
            }

            // First-time sign-in (or after admin MFA reset): generate a TOTP secret to enroll an authenticator app.
            string secret = !string.IsNullOrWhiteSpace(mfaState.TotpSecret)
                ? mfaState.TotpSecret
                : _totpService.GenerateSecret();

            if (string.IsNullOrWhiteSpace(mfaState.TotpSecret))
            {
                using SqlCommand beginCmd = Database.Procedure(connection, "dbo.User_BeginTotpEnrollment");
                beginCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = id;
                beginCmd.Parameters.Add("@TotpSecret", SqlDbType.NVarChar, 128).Value = secret;
                beginCmd.ExecuteNonQuery();
            }

            string otpAuthUri = _totpService.BuildOtpAuthUri(userName, secret);
            string qrCodeDataUri = _totpService.GenerateQrCodeDataUri(otpAuthUri);
            string enrollChallengeToken = _challengeService.CreateChallenge(id, userName, name, role, isEnrollment: true);

            return Ok(new
            {
                mfaRequired = true,
                mfaEnrolled = false,
                challengeToken = enrollChallengeToken,
                userName,
                manualEntryKey = secret,
                otpauthUri = otpAuthUri,
                qrCodeDataUri
            });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error during login for User={UserName}", trimmedUserName);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "Unable to complete sign-in right now. Please try again." });
        }
    }

    /// <summary>
    /// Step 2a (first-time authenticator enrollment): verifies a 6-digit TOTP code from the user's
    /// authenticator app, marks TOTP MFA enabled, and completes sign-in.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("mfa/enroll-verify")]
    public async Task<IActionResult> VerifyEnrollment([FromBody] MfaVerifyRequest request)
    {
        if (request == null || !_challengeService.TryValidateChallenge(request.ChallengeToken, "enroll", out MfaChallengePayload? payload) || payload == null)
        {
            return Unauthorized(new { message = "Your authenticator enrollment session has expired. Please sign in again." });
        }

        string mfaRateKey = $"mfa:{payload.UserId}";
        if (!_rateLimitService.TryAcquireRequest(mfaRateKey, MfaMaxAttemptsPerFiveMinutes, windowMinutes: 5))
        {
            Response.Headers.RetryAfter = "300";
            _logger.LogWarning("MFA enrollment rate limit exceeded for UserId={UserId}", payload.UserId);
            return StatusCode(StatusCodes.Status429TooManyRequests,
                new { message = "Too many invalid authenticator attempts. Please wait 5 minutes and try again." });
        }

        try
        {
            using SqlConnection connection = new Database(_configuration).OpenConnection();
            MfaUserState? state = ReadMfaState(connection, payload.UserId);
            if (state == null || !state.IsActive || string.IsNullOrWhiteSpace(state.TotpSecret))
            {
                return Unauthorized(new { message = "Authenticator enrollment is no longer valid. Please sign in again." });
            }

            if (!_totpService.VerifyCode(state.TotpSecret, request.Code, state.LastTotpStep, out long matchedStep))
            {
                _logger.LogWarning("Invalid TOTP code during MFA enrollment for UserId={UserId}", payload.UserId);
                return Unauthorized(new { message = "Invalid authenticator code. Enter the current 6-digit code from your app." });
            }

            using SqlCommand completeCmd = Database.Procedure(connection, "dbo.User_CompleteTotpEnrollment");
            completeCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = payload.UserId;
            completeCmd.Parameters.Add("@LastTotpStep", SqlDbType.BigInt).Value = matchedStep;
            completeCmd.ExecuteNonQuery();

            _challengeService.ConsumeChallenge(payload);
            _rateLimitService.ResetUserLimit(mfaRateKey);
            await SignInUserAsync(state.UserId, state.FullName, state.Role);

            _logger.LogInformation("UserId={UserId} completed TOTP MFA enrollment and signed in", state.UserId);
            return Ok(new { userId = state.UserId, fullName = state.FullName, role = state.Role, mfaEnabled = true });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error during MFA enrollment verification for UserId={UserId}", payload.UserId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "Unable to verify authenticator code right now." });
        }
    }

    /// <summary>
    /// Step 2b (enrolled user): verifies a 6-digit TOTP code from the enrolled authenticator app
    /// and issues the authenticated session cookie.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("mfa/verify")]
    public async Task<IActionResult> VerifyMfa([FromBody] MfaVerifyRequest request)
    {
        if (request == null || !_challengeService.TryValidateChallenge(request.ChallengeToken, "verify", out MfaChallengePayload? payload) || payload == null)
        {
            return Unauthorized(new { message = "Your verification session has expired. Please sign in again." });
        }

        string mfaRateKey = $"mfa:{payload.UserId}";
        if (!_rateLimitService.TryAcquireRequest(mfaRateKey, MfaMaxAttemptsPerFiveMinutes, windowMinutes: 5))
        {
            Response.Headers.RetryAfter = "300";
            _logger.LogWarning("MFA verification rate limit exceeded for UserId={UserId}", payload.UserId);
            return StatusCode(StatusCodes.Status429TooManyRequests,
                new { message = "Too many invalid authenticator attempts. Please wait 5 minutes and try again." });
        }

        try
        {
            using SqlConnection connection = new Database(_configuration).OpenConnection();
            MfaUserState? state = ReadMfaState(connection, payload.UserId);
            if (state == null || !state.IsActive || !state.TotpEnabled || string.IsNullOrWhiteSpace(state.TotpSecret))
            {
                return Unauthorized(new { message = "Account or authenticator state is invalid. Please sign in again." });
            }

            if (!_totpService.VerifyCode(state.TotpSecret, request.Code, state.LastTotpStep, out long matchedStep))
            {
                _logger.LogWarning("Invalid or replayed TOTP code for UserId={UserId}", payload.UserId);
                return Unauthorized(new { message = "Invalid or already used authenticator code." });
            }

            using SqlCommand stepCmd = Database.Procedure(connection, "dbo.User_UpdateTotpStep");
            stepCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = payload.UserId;
            stepCmd.Parameters.Add("@LastTotpStep", SqlDbType.BigInt).Value = matchedStep;
            stepCmd.ExecuteNonQuery();

            _challengeService.ConsumeChallenge(payload);
            _rateLimitService.ResetUserLimit(mfaRateKey);
            await SignInUserAsync(state.UserId, state.FullName, state.Role);

            _logger.LogInformation("UserId={UserId} verified TOTP MFA and signed in", state.UserId);
            return Ok(new { userId = state.UserId, fullName = state.FullName, role = state.Role, mfaEnabled = true });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error during MFA verification for UserId={UserId}", payload.UserId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "Unable to verify authenticator code right now." });
        }
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(new
        {
            userId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            fullName = User.Identity?.Name,
            role = User.FindFirstValue(ClaimTypes.Role),
            mfaEnabled = true
        });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        _logger.LogInformation("UserId={UserId} signed out", userId ?? "Unknown");
        return Ok(new { message = "Signed out." });
    }

    private async Task SignInUserAsync(int id, string fullName, string role)
    {
        List<Claim> claims =
        [
            new Claim(ClaimTypes.NameIdentifier, id.ToString()),
            new Claim(ClaimTypes.Name, fullName),
            new Claim(ClaimTypes.Role, role),
            new Claim("amr", "mfa")
        ];
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));
    }

    private static MfaUserState? ReadMfaState(SqlConnection connection, int userId)
    {
        using SqlCommand cmd = Database.Procedure(connection, "dbo.User_GetMfaState");
        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        using SqlDataReader reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        return new MfaUserState
        {
            UserId = Convert.ToInt32(reader["UserId"]),
            FullName = Convert.ToString(reader["FullName"]) ?? string.Empty,
            Role = Convert.ToString(reader["Role"]) ?? string.Empty,
            IsActive = Convert.ToBoolean(reader["IsActive"]),
            TotpSecret = reader["TotpSecret"] == DBNull.Value ? null : Convert.ToString(reader["TotpSecret"]),
            TotpEnabled = Convert.ToBoolean(reader["TotpEnabled"]),
            LastTotpStep = reader["LastTotpStep"] == DBNull.Value ? null : Convert.ToInt64(reader["LastTotpStep"])
        };
    }

    private sealed class MfaUserState
    {
        public int UserId { get; init; }
        public string FullName { get; init; } = string.Empty;
        public string Role { get; init; } = string.Empty;
        public bool IsActive { get; init; }
        public string? TotpSecret { get; init; }
        public bool TotpEnabled { get; init; }
        public long? LastTotpStep { get; init; }
    }
}
