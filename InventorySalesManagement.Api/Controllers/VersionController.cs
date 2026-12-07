using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventorySalesManagement.Api.Controllers;

[ApiController]
[Route("api")]
public class VersionController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public VersionController(IConfiguration configuration, IWebHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    /// <summary>
    /// Public build and release metadata endpoint used to verify which commit is running after deployment.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("version")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        string? infoVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        string commitSha =
            FirstNonEmpty(
                Environment.GetEnvironmentVariable("RENDER_GIT_COMMIT"),
                Environment.GetEnvironmentVariable("GITHUB_SHA"),
                Environment.GetEnvironmentVariable("GIT_COMMIT_SHA"),
                _configuration["Build:CommitSha"],
                ExtractShaFromInformationalVersion(infoVersion))
            ?? "local-dev";

        return Ok(new
        {
            application = "InventorySalesManagement.Api",
            version = assembly.GetName().Version?.ToString() ?? "1.0.0",
            informationalVersion = infoVersion ?? "1.0.0",
            commitSha,
            environment = _environment.EnvironmentName,
            timestampUtc = DateTime.UtcNow
        });
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (string? value in values)
        {
            if (!string.IsNullOrWhiteSpace(value) &&
                !value.Equals("local-docker", StringComparison.OrdinalIgnoreCase))
            {
                return value.Trim();
            }
        }
        return null;
    }

    private static string? ExtractShaFromInformationalVersion(string? infoVersion)
    {
        if (string.IsNullOrWhiteSpace(infoVersion)) return null;
        int plus = infoVersion.IndexOf('+');
        return plus >= 0 && plus + 1 < infoVersion.Length
            ? infoVersion[(plus + 1)..]
            : null;
    }
}
