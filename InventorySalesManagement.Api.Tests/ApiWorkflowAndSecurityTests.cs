using System.Data;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventorySalesManagement.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InventorySalesManagement.Api.Tests;

public sealed class ApiTestFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public string ConnectionString { get; private set; } = string.Empty;
    public string AdminUserName { get; } = $"testadmin_{Guid.NewGuid():N}"[..24];
    public string StaffUserName { get; } = $"teststaff_{Guid.NewGuid():N}"[..24];
    public string TestPassword { get; } = "ExamTest!2026";
    public int AdminUserId { get; private set; }
    public int StaffUserId { get; private set; }
    public List<int> CreatedProductIds { get; } = [];
    public List<int> CreatedCategoryIds { get; } = [];
    public List<int> CreatedSupplierIds { get; } = [];
    public List<int> CreatedReceiptIds { get; } = [];
    public List<int> CreatedSaleIds { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            string? envConn = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
            if (string.IsNullOrWhiteSpace(envConn))
            {
                string devSettingsPath = Path.GetFullPath(Path.Combine(
                    AppContext.BaseDirectory,
                    "..", "..", "..", "..",
                    "InventorySalesManagement.Api",
                    "appsettings.Development.json"));

                if (File.Exists(devSettingsPath))
                {
                    config.AddJsonFile(devSettingsPath, optional: true);
                }
            }

            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:MfaChallengeKey"] = "ExamTestSigningKey-MustBeLongEnoughForHmac256!"
            });
        });
    }

    public async Task InitializeAsync()
    {
        // Trigger host build so we can resolve the exact ConnectionString.
        using var scope = Services.CreateScope();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        ConnectionString = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DefaultConnection is not configured for integration tests.");

        var hasher = new PasswordHasher<object>();
        string adminHash = hasher.HashPassword(new object(), TestPassword);
        string staffHash = hasher.HashPassword(new object(), TestPassword);

        await using var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();

        AdminUserId = await InsertTestUserAsync(conn, "Test Exam Admin", AdminUserName, adminHash, "Administrator");
        StaffUserId = await InsertTestUserAsync(conn, "Test Exam Staff", StaffUserName, staffHash, "Sales Staff");
    }

    public new async Task DisposeAsync()
    {
        if (!string.IsNullOrWhiteSpace(ConnectionString))
        {
            await using var conn = new SqlConnection(ConnectionString);
            await conn.OpenAsync();

            // Clean up test records in FK order so the database remains clean.
            foreach (int saleId in CreatedSaleIds)
            {
                await ExecAsync(conn, "DELETE sib FROM dbo.SaleItemBatches sib JOIN dbo.SaleItems si ON si.SaleItemId = sib.SaleItemId WHERE si.SaleId = @Id", saleId);
                await ExecAsync(conn, "DELETE FROM dbo.SaleItems WHERE SaleId = @Id", saleId);
                await ExecAsync(conn, "DELETE FROM dbo.Sales WHERE SaleId = @Id", saleId);
            }
            foreach (int receiptId in CreatedReceiptIds)
            {
                await ExecAsync(conn, "DELETE FROM dbo.StockBatches WHERE StockReceiptId = @Id", receiptId);
                await ExecAsync(conn, "DELETE FROM dbo.StockReceipts WHERE StockReceiptId = @Id", receiptId);
            }
            foreach (int productId in CreatedProductIds)
            {
                await ExecAsync(conn, "DELETE sib FROM dbo.SaleItemBatches sib JOIN dbo.SaleItems si ON si.SaleItemId = sib.SaleItemId WHERE si.ProductId = @Id", productId);
                await ExecAsync(conn, "DELETE FROM dbo.SaleItems WHERE ProductId = @Id", productId);
                await ExecAsync(conn, "DELETE FROM dbo.StockBatches WHERE ProductId = @Id", productId);
                await ExecAsync(conn, "DELETE FROM dbo.Products WHERE ProductId = @Id", productId);
            }
            foreach (int supplierId in CreatedSupplierIds)
            {
                await ExecAsync(conn, "DELETE FROM dbo.Suppliers WHERE SupplierId = @Id", supplierId);
            }
            foreach (int categoryId in CreatedCategoryIds)
            {
                await ExecAsync(conn, "DELETE FROM dbo.Categories WHERE CategoryId = @Id", categoryId);
            }

            if (AdminUserId > 0) await ExecAsync(conn, "DELETE FROM dbo.Users WHERE UserId = @Id", AdminUserId);
            if (StaffUserId > 0) await ExecAsync(conn, "DELETE FROM dbo.Users WHERE UserId = @Id", StaffUserId);
        }

        await base.DisposeAsync();
    }

    private HttpClient? _adminClient;
    private HttpClient? _staffClient;

    public async Task<HttpClient> GetAdminClientAsync()
    {
        if (_adminClient == null)
        {
            _adminClient = CreateCookieClient();
            await SignInWithTotpAsync(_adminClient, AdminUserName, TestPassword);
        }
        return _adminClient;
    }

    public async Task<HttpClient> GetStaffClientAsync()
    {
        if (_staffClient == null)
        {
            _staffClient = CreateCookieClient();
            await SignInWithTotpAsync(_staffClient, StaffUserName, TestPassword);
        }
        return _staffClient;
    }

    public HttpClient CreateCookieClient()
    {
        return CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
    }

    public async Task<string> SignInWithTotpAsync(HttpClient client, string userName, string password, string? knownSecret = null)
    {
        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new { userName, password });
        loginResp.EnsureSuccessStatusCode();
        using var loginJson = await JsonDocument.ParseAsync(await loginResp.Content.ReadAsStreamAsync());
        var root = loginJson.RootElement;

        string challengeToken = root.GetProperty("challengeToken").GetString()!;
        bool enrolled = root.GetProperty("mfaEnrolled").GetBoolean();
        string secret = enrolled ? knownSecret! : root.GetProperty("manualEntryKey").GetString()!;

        var totp = new TotpService();
        string code = totp.ComputeCode(secret, totp.GetCurrentTimeStep());
        string verifyEndpoint = enrolled ? "/api/auth/mfa/verify" : "/api/auth/mfa/enroll-verify";

        var verifyResp = await client.PostAsJsonAsync(verifyEndpoint, new { challengeToken, code });
        verifyResp.EnsureSuccessStatusCode();
        return secret;
    }

    private static async Task<int> InsertTestUserAsync(SqlConnection conn, string fullName, string userName, string hash, string role)
    {
        await using var cmd = new SqlCommand("""
            INSERT INTO dbo.Users (FullName, UserName, PasswordHash, Role, IsActive)
            OUTPUT INSERTED.UserId
            VALUES (@FullName, @UserName, @PasswordHash, @Role, 1)
            """, conn);
        cmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 150).Value = fullName;
        cmd.Parameters.Add("@UserName", SqlDbType.NVarChar, 100).Value = userName;
        cmd.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 500).Value = hash;
        cmd.Parameters.Add("@Role", SqlDbType.NVarChar, 20).Value = role;
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task ExecAsync(SqlConnection conn, string sql, int id)
    {
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        await cmd.ExecuteNonQueryAsync();
    }
}

public class ApiWorkflowAndSecurityTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public ApiWorkflowAndSecurityTests(ApiTestFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task VersionEndpoint_ReturnsCommitMetadata()
    {
        HttpClient client = _factory.CreateCookieClient();
        HttpResponseMessage resp = await client.GetAsync("/api/version");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
        Assert.Equal("InventorySalesManagement.Api", doc.RootElement.GetProperty("application").GetString());
        Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("commitSha").GetString()));
    }

    [Fact]
    public async Task MfaEnforcement_PasswordAloneCannotAccessProtectedApi_TotpSucceeds()
    {
        // Use a dedicated user so we deterministically verify enrollment -> protected failure before MFA -> success after MFA.
        string tempUser = $"mfatest_{Guid.NewGuid():N}"[..20];
        var hasher = new PasswordHasher<object>();
        int tempUserId;
        await using (var conn = new SqlConnection(_factory.ConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("""
                INSERT INTO dbo.Users (FullName, UserName, PasswordHash, Role, IsActive)
                OUTPUT INSERTED.UserId
                VALUES (N'MFA Gate Tester', @UserName, @Hash, N'Sales Staff', 1)
                """, conn);
            cmd.Parameters.AddWithValue("@UserName", tempUser);
            cmd.Parameters.AddWithValue("@Hash", hasher.HashPassword(new object(), _factory.TestPassword));
            tempUserId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        try
        {
            HttpClient client = _factory.CreateCookieClient();

            // 0. Unauthenticated request is rejected with 401.
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/products")).StatusCode);

            // 1. Password-only login returns MFA enrollment challenge, NOT a session cookie.
            var loginResp = await client.PostAsJsonAsync("/api/auth/login", new { userName = tempUser, password = _factory.TestPassword });
            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

            using var loginDoc = await JsonDocument.ParseAsync(await loginResp.Content.ReadAsStreamAsync());
            Assert.True(loginDoc.RootElement.GetProperty("mfaRequired").GetBoolean());
            Assert.False(loginDoc.RootElement.GetProperty("mfaEnrolled").GetBoolean());

            // Protected API resources must still reject with 401 after password-only step.
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/products")).StatusCode);

            string challengeToken = loginDoc.RootElement.GetProperty("challengeToken").GetString()!;
            string secret = loginDoc.RootElement.GetProperty("manualEntryKey").GetString()!;

            // 2. Wrong TOTP code fails with 401 and still blocks protected APIs.
            var badVerify = await client.PostAsJsonAsync("/api/auth/mfa/enroll-verify", new { challengeToken, code = "000000" });
            Assert.Equal(HttpStatusCode.Unauthorized, badVerify.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);

            // 3. Valid TOTP code completes enrollment and signs in.
            var totp = new TotpService();
            string code = totp.ComputeCode(secret, totp.GetCurrentTimeStep());
            var okVerify = await client.PostAsJsonAsync("/api/auth/mfa/enroll-verify", new { challengeToken, code });
            Assert.Equal(HttpStatusCode.OK, okVerify.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/products")).StatusCode);

            // 4. Subsequent sign-in requires /api/auth/mfa/verify and rejects replaying the same code in the same 30s window.
            await client.PostAsync("/api/auth/logout", null);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);

            var secondLogin = await client.PostAsJsonAsync("/api/auth/login", new { userName = tempUser, password = _factory.TestPassword });
            using var secondDoc = await JsonDocument.ParseAsync(await secondLogin.Content.ReadAsStreamAsync());
            Assert.True(secondDoc.RootElement.GetProperty("mfaEnrolled").GetBoolean());
            string secondChallenge = secondDoc.RootElement.GetProperty("challengeToken").GetString()!;

            var replayResp = await client.PostAsJsonAsync("/api/auth/mfa/verify", new { challengeToken = secondChallenge, code });
            Assert.Equal(HttpStatusCode.Unauthorized, replayResp.StatusCode);
        }
        finally
        {
            await using var conn = new SqlConnection(_factory.ConnectionString);
            await conn.OpenAsync();
            await using var del = new SqlCommand("DELETE FROM dbo.Users WHERE UserId = @Id", conn);
            del.Parameters.AddWithValue("@Id", tempUserId);
            await del.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task Authorization_AdminSucceedsAndSalesStaffIsDeniedOnRestrictedEndpoints()
    {
        HttpClient adminClient = await GetAdminClientAsync();
        HttpClient staffClient = await GetStaffClientAsync();

        // Permitted for Administrator
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/api/suppliers")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/api/overview/financial")).StatusCode);

        // Sales Staff can access sales products, but is denied (403) on admin-only resources
        Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync("/api/sales/products")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/suppliers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/overview/financial")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.PostAsJsonAsync("/api/products", new
        {
            categoryId = 1,
            productName = "Unauthorized Product",
            sellingPrice = 10m,
            reorderLevel = 1,
            unit = "pcs",
            isActive = true
        })).StatusCode);
    }

    [Fact]
    public async Task EndToEndSalesWorkflow_SucceedsAndEnforcesInsufficientStockRule()
    {
        HttpClient adminClient = await GetAdminClientAsync();
        HttpClient staffClient = await GetStaffClientAsync();

        string suffix = Guid.NewGuid().ToString("N")[..8];
        string catName = $"ExamCat_{suffix}";
        string prodName = $"ExamProd_{suffix}";
        string supName = $"ExamSup_{suffix}";

        // 1. Admin creates category, product, supplier
        Assert.Equal(HttpStatusCode.OK, (await adminClient.PostAsJsonAsync("/api/categories", new
        {
            categoryName = catName,
            description = "Automated test category",
            isActive = true
        })).StatusCode);

        int categoryId = await LookupIdAsync("SELECT CategoryId FROM dbo.Categories WHERE CategoryName = @Name", catName);
        _factory.CreatedCategoryIds.Add(categoryId);

        Assert.Equal(HttpStatusCode.OK, (await adminClient.PostAsJsonAsync("/api/products", new
        {
            categoryId,
            productName = prodName,
            sellingPrice = 250m,
            reorderLevel = 3,
            unit = "Box",
            isActive = true
        })).StatusCode);

        int productId = await LookupIdAsync("SELECT ProductId FROM dbo.Products WHERE ProductName = @Name", prodName);
        _factory.CreatedProductIds.Add(productId);

        var supResp = await adminClient.PostAsJsonAsync("/api/suppliers", new
        {
            supplierName = supName,
            phone = "0788000000",
            email = $"sup_{suffix}@example.test",
            address = "Kigali",
            isActive = true
        });
        Assert.Equal(HttpStatusCode.Created, supResp.StatusCode);
        int supplierId = await LookupIdAsync("SELECT SupplierId FROM dbo.Suppliers WHERE SupplierName = @Name", supName);
        _factory.CreatedSupplierIds.Add(supplierId);

        // 2. Admin receives 10 units of stock
        var receiptResp = await adminClient.PostAsJsonAsync("/api/receipts", new
        {
            supplierId,
            notes = "Test receipt",
            items = new[]
            {
                new { productId, quantity = 10, unitCost = 120m, expiryDate = DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd") }
            }
        });
        Assert.Equal(HttpStatusCode.Created, receiptResp.StatusCode);
        using var receiptDoc = await JsonDocument.ParseAsync(await receiptResp.Content.ReadAsStreamAsync());
        int receiptId = receiptDoc.RootElement.GetProperty("receiptId").GetInt32();
        _factory.CreatedReceiptIds.Add(receiptId);

        // 3. Sales Staff completes a valid sale of 4 units
        var saleResp = await staffClient.PostAsJsonAsync("/api/sales", new
        {
            items = new[] { new { productId, quantity = 4 } }
        });
        Assert.Equal(HttpStatusCode.Created, saleResp.StatusCode);
        using var saleDoc = await JsonDocument.ParseAsync(await saleResp.Content.ReadAsStreamAsync());
        int saleId = saleDoc.RootElement.GetProperty("saleId").GetInt32();
        _factory.CreatedSaleIds.Add(saleId);

        // 4. Verify sale details & deducted stock (10 - 4 = 6)
        var detailResp = await staffClient.GetAsync($"/api/sales/{saleId}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        Assert.Equal(6, await GetAvailableStockAsync(adminClient, productId));

        // 5. Domain-rule failure: requesting 20 when only 6 remain must fail with 400 and leave stock at 6
        var failSaleResp = await staffClient.PostAsJsonAsync("/api/sales", new
        {
            items = new[] { new { productId, quantity = 20 } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, failSaleResp.StatusCode);
        string failBody = await failSaleResp.Content.ReadAsStringAsync();
        Assert.Contains("Insufficient stock", failBody, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(6, await GetAvailableStockAsync(adminClient, productId));

        // 6. Sales Staff cannot cancel a sale (403); Administrator can cancel (200) and restore stock to 10
        var staffCancel = await staffClient.PostAsJsonAsync($"/api/sales/{saleId}/cancel", new { reason = "Staff attempt" });
        Assert.Equal(HttpStatusCode.Forbidden, staffCancel.StatusCode);

        var adminCancel = await adminClient.PostAsJsonAsync($"/api/sales/{saleId}/cancel", new { reason = "Test cleanup" });
        Assert.Equal(HttpStatusCode.OK, adminCancel.StatusCode);
        Assert.Equal(10, await GetAvailableStockAsync(adminClient, productId));
    }

    [Fact]
    public async Task AbuseProtection_EnforcesLoginRateLimitAndBoundedSalePayload()
    {
        HttpClient client = _factory.CreateCookieClient();
        string probeUser = $"ratelimit_{Guid.NewGuid():N}";

        HttpResponseMessage? lastResp = null;
        for (int i = 0; i < 11; i++)
        {
            lastResp = await client.PostAsJsonAsync("/api/auth/login", new
            {
                userName = probeUser,
                password = "WrongPassword!123"
            });
        }

        Assert.NotNull(lastResp);
        Assert.Equal(HttpStatusCode.TooManyRequests, lastResp!.StatusCode);

        HttpClient staffClient = await GetStaffClientAsync();
        var oversizedItems = Enumerable.Range(1, 101).Select(i => new { productId = i, quantity = 1 }).ToArray();
        var tooManyLinesResp = await staffClient.PostAsJsonAsync("/api/sales", new { items = oversizedItems });
        Assert.Equal(HttpStatusCode.BadRequest, tooManyLinesResp.StatusCode);
    }

    [Fact]
    public async Task DeactivatingUser_ImmediatelyInvalidatesCachedSession()
    {
        HttpClient adminClient = await GetAdminClientAsync();
        string tempUser = $"revoke_{Guid.NewGuid():N}"[..20];
        var createResp = await adminClient.PostAsJsonAsync("/api/users", new
        {
            fullName = "Revoke Check Staff",
            userName = tempUser,
            password = _factory.TestPassword,
            role = "Sales Staff"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        int userId = await LookupIdAsync("SELECT UserId FROM dbo.Users WHERE UserName = @Name", tempUser);

        try
        {
            HttpClient tempClient = _factory.CreateCookieClient();
            await _factory.SignInWithTotpAsync(tempClient, tempUser, _factory.TestPassword);

            // Warm principal validation cache
            Assert.Equal(HttpStatusCode.OK, (await tempClient.GetAsync("/api/auth/me")).StatusCode);

            // Admin deactivates the user -> cache must be invalidated immediately
            var updateResp = await adminClient.PutAsJsonAsync($"/api/users/{userId}", new
            {
                fullName = "Revoke Check Staff",
                role = "Sales Staff",
                isActive = false
            });
            Assert.Equal(HttpStatusCode.NoContent, updateResp.StatusCode);

            // Subsequent request with the previously valid cookie must be rejected with 401
            Assert.Equal(HttpStatusCode.Unauthorized, (await tempClient.GetAsync("/api/auth/me")).StatusCode);
        }
        finally
        {
            await adminClient.DeleteAsync($"/api/users/{userId}");
        }
    }

    private Task<HttpClient> GetAdminClientAsync() => _factory.GetAdminClientAsync();
    private Task<HttpClient> GetStaffClientAsync() => _factory.GetStaffClientAsync();

    private async Task<int> LookupIdAsync(string sql, string name)
    {
        await using var conn = new SqlConnection(_factory.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Name", name);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task<int> GetAvailableStockAsync(HttpClient client, int productId)
    {
        var resp = await client.GetAsync("/api/products");
        resp.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
        foreach (var p in doc.RootElement.EnumerateArray())
        {
            if (p.GetProperty("productId").GetInt32() == productId)
            {
                return p.GetProperty("availableQuantity").GetInt32();
            }
        }
        throw new InvalidOperationException($"Product {productId} not found.");
    }
}
