using System.Data;
using System.IO.Compression;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using InventorySalesManagement.Api.Security;
using InventorySalesManagement.Api.Services;

static string ResolveContentRoot()
{
    string cwd = Directory.GetCurrentDirectory();
    if (Directory.Exists(Path.Combine(cwd, "wwwroot")))
        return cwd;

    string nestedApiDir = Path.Combine(cwd, "InventorySalesManagement.Api");
    if (Directory.Exists(Path.Combine(nestedApiDir, "wwwroot")))
        return nestedApiDir;

    DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir != null)
    {
        if (Directory.Exists(Path.Combine(dir.FullName, "wwwroot")))
            return dir.FullName;
        dir = dir.Parent;
    }

    return cwd;
}

string contentRoot = ResolveContentRoot();
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = contentRoot,
    WebRootPath = Path.Combine(contentRoot, "wwwroot")
});

// The default configuration loads environment-specific settings for the current environment.
// Controllers handle API requests. Swagger helps us test them.
builder.Services.AddControllers();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configure Gemini AI Settings from appsettings.json
builder.Services.Configure<GeminiSettings>(builder.Configuration.GetSection("Gemini"));

// Add AI Assistant and Security services
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IDataCacheService, DataCacheService>();
builder.Services.AddHttpClient(); // For Gemini API calls
builder.Services.AddSingleton<ITotpService, TotpService>();
builder.Services.AddSingleton<IMfaChallengeService, MfaChallengeService>();
builder.Services.AddScoped<IAiSecurityPolicy, AiSecurityPolicy>();
builder.Services.AddScoped<IAiContextBuilder, AiContextBuilder>();
builder.Services.AddScoped<IAiAuditLogger, AiAuditLogger>();
builder.Services.AddSingleton<IRateLimitService, RateLimitService>();

// Register AI service:
// - Enabled == false -> DisabledAiService (honors disabled setting)
// - Enabled == true + ApiKey set -> GeminiAiService
// - Enabled == true + ApiKey empty -> MockAiService (context-grounded local fallback)
var geminiSettings = builder.Configuration.GetSection("Gemini").Get<GeminiSettings>();
if (geminiSettings?.Enabled == false)
{
    builder.Services.AddScoped<IAiService, DisabledAiService>();
}
else if (!string.IsNullOrWhiteSpace(geminiSettings?.ApiKey))
{
    builder.Services.AddScoped<IAiService, GeminiAiService>();
}
else
{
    builder.Services.AddScoped<IAiService, MockAiService>();
}

builder.Services.AddScoped<IAiOrchestrator, AiOrchestrator>();

// A cookie remembers a signed-in user between requests.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "InventoryGroup.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = 401;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = 403;
            return Task.CompletedTask;
        };

        // Check the account is still active and still has the same role (cached briefly and invalidated on user updates).
        options.Events.OnValidatePrincipal = async context =>
        {
            string? id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            string? role = context.Principal?.FindFirstValue(ClaimTypes.Role);
            bool valid = false;

            if (int.TryParse(id, out int userId) && !string.IsNullOrEmpty(role))
            {
                var cache = context.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
                string cacheKey = $"user-auth:{userId}";
                if (cache.TryGetValue<(bool IsActive, string Role)>(cacheKey, out var cachedUser))
                {
                    valid = cachedUser.IsActive && cachedUser.Role == role;
                }
                else
                {
                    string? connectionString = context.HttpContext.RequestServices
                        .GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection");

                    if (!string.IsNullOrWhiteSpace(connectionString))
                    {
                        try
                        {
                            using SqlConnection connection = new SqlConnection(connectionString);
                            using SqlCommand command = new SqlCommand("dbo.User_GetById", connection);
                            command.CommandType = CommandType.StoredProcedure;
                            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
                            await connection.OpenAsync();
                            using SqlDataReader reader = await command.ExecuteReaderAsync();
                            if (await reader.ReadAsync())
                            {
                                bool isActive = (bool)reader["IsActive"];
                                string dbRole = (string)reader["Role"];
                                cache.Set(cacheKey, (isActive, dbRole), TimeSpan.FromSeconds(15));
                                valid = isActive && dbRole == role;
                            }
                        }
                        catch (SqlException)
                        {
                            valid = false;
                        }
                    }
                }
            }

            if (!valid) context.RejectPrincipal();
        };
    });
builder.Services.AddAuthorization();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();
app.UseForwardedHeaders();
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseResponseCompression();
app.UseHttpsRedirection();
app.UseDefaultFiles();
// Cache immutable third-party libraries (/lib/*) while keeping app pages and scripts fresh.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        if (context.Context.Request.Path.StartsWithSegments("/lib", StringComparison.OrdinalIgnoreCase))
        {
            context.Context.Response.Headers.CacheControl = "public, max-age=604800";
        }
        else
        {
            context.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
        }
    }
});
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program { }
