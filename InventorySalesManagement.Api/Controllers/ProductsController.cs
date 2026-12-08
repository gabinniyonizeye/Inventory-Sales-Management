using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Services;
using System.Data;

namespace InventorySalesManagement.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ProductsController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly IDataCacheService _cacheService;
        private readonly ILogger<ProductsController> _logger;

        public ProductsController(IConfiguration configuration, IDataCacheService cacheService, ILogger<ProductsController> logger)
        {
            _configuration = configuration;
            _cacheService = cacheService;
            _logger = logger;
        }

        // 1. LIST + SEARCH + BRANCH STOCK CALCULATION (Everyone can view)
        [HttpGet]
        public async Task<IActionResult> GetProducts(string? search, int? categoryId, int? branchId = null)
        {
            var products = new List<Product>();
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;

            try
            {
                if (string.IsNullOrEmpty(search) && !categoryId.HasValue && !branchId.HasValue)
                {
                    var cached = await _cacheService.GetOrCreateAsync("products:all", TimeSpan.FromSeconds(10),
                        () => QueryProductsAsync(connectionString, null, null, null));
                    return Ok(cached);
                }

                products = await QueryProductsAsync(connectionString, search, categoryId, branchId);
                return Ok(products);
            }
            catch (SqlException ex)
            {
                _logger.LogError(ex, "Database error loading products.");
                return StatusCode(500, new { message = "Could not load products. Please try again." });
            }
        }

        private static async Task<List<Product>> QueryProductsAsync(string connectionString, string? search, int? categoryId, int? branchId)
        {
            var products = new List<Product>();
            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand("dbo.Product_GetAll", conn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@SearchTerm", (object?)search ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@CategoryId", (object?)categoryId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@BranchId", (object?)branchId ?? DBNull.Value);

                await conn.OpenAsync();
                using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        products.Add(new Product
                        {
                            ProductId = reader.GetInt32(reader.GetOrdinal("ProductId")),
                            ProductName = reader.GetString(reader.GetOrdinal("ProductName")),
                            CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
                            CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                            SellingPrice = reader.GetDecimal(reader.GetOrdinal("SellingPrice")),
                            ReorderLevel = reader.GetInt32(reader.GetOrdinal("ReorderLevel")),
                            Unit = reader.GetString(reader.GetOrdinal("Unit")),
                            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                            AvailableQuantity = reader.GetInt32(reader.GetOrdinal("AvailableQuantity"))
                        });
                    }
                }
            }
            return products;
        }

        // 2. ADD (Admin only)
        [HttpPost]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> CreateProduct([FromBody] Product product)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;

            if (string.IsNullOrWhiteSpace(product.ProductName) || string.IsNullOrWhiteSpace(product.Unit))
                return BadRequest("Product name and unit are required.");
            if (!await ActiveCategoryExists(connectionString, product.CategoryId))
                return BadRequest("Select an active category.");

            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand("dbo.Product_Save", conn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@CategoryId", product.CategoryId);
                cmd.Parameters.AddWithValue("@ProductName", product.ProductName.Trim());
                cmd.Parameters.AddWithValue("@SellingPrice", product.SellingPrice);
                cmd.Parameters.AddWithValue("@ReorderLevel", product.ReorderLevel);
                cmd.Parameters.AddWithValue("@Unit", product.Unit.Trim());
                cmd.Parameters.AddWithValue("@IsActive", product.IsActive);
                await conn.OpenAsync();
                await cmd.ExecuteNonQueryAsync();
            }
            _cacheService.InvalidateAll();
            return Ok("Product created successfully.");
        }

        // 3. EDIT (Admin only)
        [HttpPut("{id}")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] Product product)
        {
            if (id != product.ProductId) return BadRequest("ID mismatch");
            if (!ModelState.IsValid) return BadRequest(ModelState);

            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;
            if (string.IsNullOrWhiteSpace(product.ProductName) || string.IsNullOrWhiteSpace(product.Unit))
                return BadRequest("Product name and unit are required.");
            if (!await ActiveCategoryExists(connectionString, product.CategoryId))
                return BadRequest("Select an active category.");
            using (SqlConnection checkConnection = new SqlConnection(connectionString))
            using (SqlCommand check = new SqlCommand("SELECT COUNT(*) FROM dbo.Products WHERE ProductId=@id", checkConnection))
            {
                check.Parameters.Add("@id", SqlDbType.Int).Value = id;
                await checkConnection.OpenAsync();
                if (Convert.ToInt32(await check.ExecuteScalarAsync()) == 0) return NotFound("Product not found.");
            }
            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand("dbo.Product_Save", conn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@ProductId", product.ProductId);
                cmd.Parameters.AddWithValue("@CategoryId", product.CategoryId);
                cmd.Parameters.AddWithValue("@ProductName", product.ProductName.Trim());
                cmd.Parameters.AddWithValue("@SellingPrice", product.SellingPrice);
                cmd.Parameters.AddWithValue("@ReorderLevel", product.ReorderLevel);
                cmd.Parameters.AddWithValue("@Unit", product.Unit.Trim());
                cmd.Parameters.AddWithValue("@IsActive", product.IsActive);
                await conn.OpenAsync();
                await cmd.ExecuteNonQueryAsync();
            }
            _cacheService.InvalidateAll();
            return Ok("Product updated successfully.");
        }

        // 4. ACTIVATE / DEACTIVATE (Admin only)
        [HttpPut("{id}/toggle")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> ToggleProductStatus(int id)
        {
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;
            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand("UPDATE dbo.Products SET IsActive = ~IsActive WHERE ProductId = @Id", conn))
            {
                cmd.Parameters.AddWithValue("@Id", id);
                await conn.OpenAsync();
                int rows = await cmd.ExecuteNonQueryAsync();
                if (rows == 0) return NotFound("Product not found.");
            }
            _cacheService.InvalidateAll();
            return Ok("Product status updated successfully.");
        }

        // Delete the product and its related history in one database transaction.
        [HttpDelete("{id:int}")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            if (id <= 0) return BadRequest(new { message = "Invalid product ID." });
            try
            {
                using SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection"));
                using SqlCommand command = new SqlCommand("dbo.Product_DeleteWithHistory", connection);
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.Add("@ProductId", SqlDbType.Int).Value = id;
                await connection.OpenAsync();
                await command.ExecuteNonQueryAsync();
                _cacheService.InvalidateAll();
                return Ok(new { message = "Product deleted." });
            }
            catch (SqlException ex) when (ex.Number == 50020)
            {
                return NotFound(new { message = "Product not found." });
            }
            catch (SqlException ex) when (ex.Number == 50026)
            {
                return Conflict(new { message = "Stock is being updated. Please try again." });
            }
            catch (SqlException ex) when (ex.Number == 50028)
            {
                return Conflict(new { message = "This product has inconsistent stock records and cannot be deleted automatically." });
            }
            catch (SqlException)
            {
                return StatusCode(500, new { message = "The product could not be deleted. Please try again." });
            }
        }

        private static async Task<bool> ActiveCategoryExists(string connectionString, int categoryId)
        {
            using SqlConnection connection = new SqlConnection(connectionString);
            using SqlCommand command = new SqlCommand("SELECT COUNT(*) FROM dbo.Categories WHERE CategoryId=@id AND IsActive=1", connection);
            command.Parameters.Add("@id", SqlDbType.Int).Value = categoryId;
            await connection.OpenAsync();
            return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
        }
    }
}
