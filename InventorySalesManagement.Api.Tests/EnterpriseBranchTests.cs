using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Tests;

public class EnterpriseBranchTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public EnterpriseBranchTests(ApiTestFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HealthProbesAndSecurityHeaders_WorkAsExpected()
    {
        HttpClient client = _factory.CreateCookieClient();
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "trace-exam-123");

        HttpResponseMessage live = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal("trace-exam-123", live.Headers.GetValues("X-Correlation-ID").Single());
        Assert.Equal("nosniff", live.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", live.Headers.GetValues("X-Frame-Options").Single());

        HttpResponseMessage ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    [Fact]
    public async Task MultiBranch_StockTransferAndBranchScopedSale_WorkEndToEndAndEnforceRbac()
    {
        HttpClient adminClient = await _factory.GetAdminClientAsync();
        HttpClient staffClient = await _factory.GetStaffClientAsync();

        string suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        int whBranchId = 0, storeBranchId = 0, catId = 0, prodId = 0, supId = 0;

        try
        {
            // 1. Sales Staff cannot create branches or transfer stock (403)
            var staffCreateBranch = await staffClient.PostAsJsonAsync("/api/branches", new
            {
                branchCode = $"NO{suffix}",
                branchName = "Unauthorized Branch",
                country = "Rwanda",
                city = "Kigali",
                currencyCode = "RWF",
                timeZoneId = "Africa/Kigali",
                isWarehouse = false,
                isActive = true
            });
            Assert.Equal(HttpStatusCode.Forbidden, staffCreateBranch.StatusCode);

            // 2. Admin creates Warehouse branch & Retail Store branch
            var whResp = await adminClient.PostAsJsonAsync("/api/branches", new
            {
                branchCode = $"WH{suffix}",
                branchName = $"Test Warehouse {suffix}",
                country = "Rwanda",
                city = "Kigali",
                currencyCode = "RWF",
                timeZoneId = "Africa/Kigali",
                isWarehouse = true,
                isActive = true
            });
            Assert.Equal(HttpStatusCode.Created, whResp.StatusCode);
            using (var doc = await JsonDocument.ParseAsync(await whResp.Content.ReadAsStreamAsync()))
                whBranchId = doc.RootElement.GetProperty("branchId").GetInt32();

            var storeResp = await adminClient.PostAsJsonAsync("/api/branches", new
            {
                branchCode = $"ST{suffix}",
                branchName = $"Test Store {suffix}",
                country = "France",
                city = "Paris",
                currencyCode = "EUR",
                timeZoneId = "Europe/Paris",
                isWarehouse = false,
                isActive = true
            });
            Assert.Equal(HttpStatusCode.Created, storeResp.StatusCode);
            using (var doc = await JsonDocument.ParseAsync(await storeResp.Content.ReadAsStreamAsync()))
                storeBranchId = doc.RootElement.GetProperty("branchId").GetInt32();

            // 3. Create category, product, supplier & receive 20 units into Warehouse branch
            Assert.Equal(HttpStatusCode.OK, (await adminClient.PostAsJsonAsync("/api/categories", new
            {
                categoryName = $"EntCat_{suffix}",
                description = "Enterprise test",
                isActive = true
            })).StatusCode);
            catId = await LookupIdAsync("SELECT CategoryId FROM dbo.Categories WHERE CategoryName = @Name", $"EntCat_{suffix}");

            Assert.Equal(HttpStatusCode.OK, (await adminClient.PostAsJsonAsync("/api/products", new
            {
                categoryId = catId,
                productName = $"EntProd_{suffix}",
                sellingPrice = 500m,
                reorderLevel = 2,
                unit = "Box",
                isActive = true
            })).StatusCode);
            prodId = await LookupIdAsync("SELECT ProductId FROM dbo.Products WHERE ProductName = @Name", $"EntProd_{suffix}");

            Assert.Equal(HttpStatusCode.Created, (await adminClient.PostAsJsonAsync("/api/suppliers", new
            {
                supplierName = $"EntSup_{suffix}",
                phone = "0788111222",
                email = $"ent_{suffix}@example.test",
                address = "Global",
                isActive = true
            })).StatusCode);
            supId = await LookupIdAsync("SELECT SupplierId FROM dbo.Suppliers WHERE SupplierName = @Name", $"EntSup_{suffix}");

            var recResp = await adminClient.PostAsJsonAsync("/api/receipts", new
            {
                supplierId = supId,
                branchId = whBranchId,
                notes = "Warehouse stock",
                items = new[]
                {
                    new { productId = prodId, quantity = 20, unitCost = 300m, expiryDate = DateTime.UtcNow.AddDays(60).ToString("yyyy-MM-dd") }
                }
            });
            Assert.Equal(HttpStatusCode.Created, recResp.StatusCode);

            Assert.Equal(20, await GetBranchProductQtyAsync(adminClient, whBranchId, prodId));
            Assert.Equal(0, await GetBranchProductQtyAsync(adminClient, storeBranchId, prodId));

            // 4. Sales Staff cannot transfer stock (403)
            var staffTrf = await staffClient.PostAsJsonAsync("/api/transfers", new
            {
                fromBranchId = whBranchId,
                toBranchId = storeBranchId,
                productId = prodId,
                quantity = 5
            });
            Assert.Equal(HttpStatusCode.Forbidden, staffTrf.StatusCode);

            // 5. Admin transfers 7 units from Warehouse -> Store (FEFO atomic)
            var trfResp = await adminClient.PostAsJsonAsync("/api/transfers", new
            {
                fromBranchId = whBranchId,
                toBranchId = storeBranchId,
                productId = prodId,
                quantity = 7,
                notes = "Store replenishment"
            });
            Assert.Equal(HttpStatusCode.Created, trfResp.StatusCode);
            Assert.Equal(13, await GetBranchProductQtyAsync(adminClient, whBranchId, prodId));
            Assert.Equal(7, await GetBranchProductQtyAsync(adminClient, storeBranchId, prodId));

            // 6. Over-transfer rejected with 400 Bad Request
            var badTrf = await adminClient.PostAsJsonAsync("/api/transfers", new
            {
                fromBranchId = whBranchId,
                toBranchId = storeBranchId,
                productId = prodId,
                quantity = 999
            });
            Assert.Equal(HttpStatusCode.BadRequest, badTrf.StatusCode);

            // 7. Branch-scoped sale in Store deducts only from Store (7 -> 4), leaving Warehouse at 13
            var saleResp = await staffClient.PostAsJsonAsync("/api/sales", new
            {
                branchId = storeBranchId,
                items = new[] { new { productId = prodId, quantity = 3 } }
            });
            Assert.Equal(HttpStatusCode.Created, saleResp.StatusCode);
            Assert.Equal(4, await GetBranchProductQtyAsync(adminClient, storeBranchId, prodId));
            Assert.Equal(13, await GetBranchProductQtyAsync(adminClient, whBranchId, prodId));

            // 8. Both roles can view transfer history
            Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync($"/api/transfers?branchId={storeBranchId}")).StatusCode);
        }
        finally
        {
            await using var conn = new SqlConnection(_factory.ConnectionString);
            await conn.OpenAsync();
            if (prodId > 0)
            {
                await ExecAsync(conn, "DELETE FROM dbo.StockTransferItems WHERE ProductId = @Id", prodId);
                await ExecAsync(conn, "DELETE sib FROM dbo.SaleItemBatches sib JOIN dbo.SaleItems si ON si.SaleItemId = sib.SaleItemId WHERE si.ProductId = @Id", prodId);
                await ExecAsync(conn, "DELETE FROM dbo.SaleItems WHERE ProductId = @Id", prodId);
                await ExecAsync(conn, "DELETE s FROM dbo.Sales s WHERE s.BranchId IN (@B1, @B2)", whBranchId, storeBranchId);
                await ExecAsync(conn, "DELETE FROM dbo.StockBatches WHERE ProductId = @Id", prodId);
                await ExecAsync(conn, "DELETE FROM dbo.Products WHERE ProductId = @Id", prodId);
            }
            if (whBranchId > 0 || storeBranchId > 0)
            {
                await ExecAsync(conn, "DELETE FROM dbo.StockTransfers WHERE FromBranchId IN (@B1, @B2) OR ToBranchId IN (@B1, @B2)", whBranchId, storeBranchId);
                await ExecAsync(conn, "DELETE FROM dbo.StockReceipts WHERE BranchId IN (@B1, @B2)", whBranchId, storeBranchId);
                await ExecAsync(conn, "DELETE FROM dbo.Branches WHERE BranchId IN (@B1, @B2)", whBranchId, storeBranchId);
            }
            if (supId > 0) await ExecAsync(conn, "DELETE FROM dbo.Suppliers WHERE SupplierId = @Id", supId);
            if (catId > 0) await ExecAsync(conn, "DELETE FROM dbo.Categories WHERE CategoryId = @Id", catId);
        }
    }

    private async Task<int> LookupIdAsync(string sql, string name)
    {
        await using var conn = new SqlConnection(_factory.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Name", name);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task<int> GetBranchProductQtyAsync(HttpClient client, int branchId, int productId)
    {
        var resp = await client.GetAsync($"/api/branches/{branchId}/inventory");
        resp.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.GetProperty("productId").GetInt32() == productId)
                return item.GetProperty("availableQuantity").GetInt32();
        }
        return 0;
    }

    private static async Task ExecAsync(SqlConnection conn, string sql, int id1, int id2 = 0)
    {
        await using var cmd = new SqlCommand(sql, conn);
        if (sql.Contains("@Id")) cmd.Parameters.AddWithValue("@Id", id1);
        if (sql.Contains("@B1")) cmd.Parameters.AddWithValue("@B1", id1);
        if (sql.Contains("@B2")) cmd.Parameters.AddWithValue("@B2", id2);
        await cmd.ExecuteNonQueryAsync();
    }
}
