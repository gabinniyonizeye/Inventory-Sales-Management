using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using InventorySalesManagement.Api.Models;
using System.Data;

namespace InventorySalesManagement.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductsController : ControllerBase
    {
        private readonly IConfiguration _configuration;

        public ProductsController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        // 1. LIST + SEARCH + STOCK CALCULATION (Everyone can view)
        [HttpGet]
        public async Task<IActionResult> GetProducts(string? search, int? categoryId)
        {
            var products = new List<Product>();
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;

            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand("dbo.Product_GetAll", conn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@SearchTerm", (object?)search ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@CategoryId", (object?)categoryId ?? DBNull.Value);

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
            return Ok(products);
        }

        // 2. ADD (Admin only)
        [HttpPost]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> CreateProduct([FromBody] Product product)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;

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
            return Ok("Product status updated successfully.");
        }
    }
}