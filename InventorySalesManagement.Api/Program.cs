using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;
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

// Load local appsettings.Development.json even when launched directly via the .exe (e.g. VS Folder View),
// while keeping User Secrets, environment variables, and command-line arguments at higher precedence.
builder.Configuration.AddJsonFile(
    Path.Combine(contentRoot, "appsettings.Development.json"),
    optional: true,
    reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();
builder.Configuration.AddCommandLine(args);

// Controllers handle API requests. Swagger helps us test them.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configure Gemini AI Settings from appsettings.json
builder.Services.Configure<GeminiSettings>(builder.Configuration.GetSection("Gemini"));

// Add AI Assistant services
builder.Services.AddHttpClient(); // For Gemini API calls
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

        // Check the account is still active and still has the same role.
        options.Events.OnValidatePrincipal = async context =>
        {
            string? id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            string? role = context.Principal?.FindFirstValue(ClaimTypes.Role);
            string? connectionString = context.HttpContext.RequestServices
                .GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection");
            bool valid = false;

            if (int.TryParse(id, out int userId) && !string.IsNullOrWhiteSpace(connectionString))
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
                        valid = (bool)reader["IsActive"] && (string)reader["Role"] == role;
                    }
                }
                catch (SqlException)
                {
                    valid = false;
                }
            }

            if (!valid) context.RejectPrincipal();
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();
bool hasLocalDevConfig = File.Exists(Path.Combine(contentRoot, "appsettings.Development.json"));
if (app.Environment.IsDevelopment() || hasLocalDevConfig)
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseHttpsRedirection();
app.UseDefaultFiles();
// Ask the browser to check for updated pages and styles on each visit.
// This prevents an older screen from being mixed with a newer application.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        context.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
    }
});
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
