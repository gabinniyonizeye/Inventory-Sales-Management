using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);

// Controllers handle API requests. Swagger helps us test them.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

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
if (app.Environment.IsDevelopment())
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
