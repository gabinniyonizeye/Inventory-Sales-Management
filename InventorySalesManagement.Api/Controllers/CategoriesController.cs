using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using InventorySalesManagement.Api.Models;
using System.Data;

namespace InventorySalesManagement.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class CategoriesController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<CategoriesController> _logger;

        public CategoriesController(IConfiguration configuration, ILogger<CategoriesController> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        // 1. LIST (Everyone can view)
        [HttpGet]
        public async Task<IActionResult> GetCategories()
        {
            var categories = new List<Category>();
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                using (SqlCommand cmd = new SqlCommand("dbo.Category_GetAll", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    await conn.OpenAsync();
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            categories.Add(new Category
                            {
                                CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
                                CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                                Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
                                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
                            });
                        }
                    }
                }
                return Ok(categories);
            }
            catch (SqlException ex)
            {
                _logger.LogError(ex, "Database error loading categories.");
                return StatusCode(500, new { message = "Could not load categories. Please try again." });
            }
        }

        // 2. ADD (Admin only)
        [HttpPost]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> CreateCategory([FromBody] Category category)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            if (string.IsNullOrWhiteSpace(category.CategoryName)) return BadRequest("Category name is required.");
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;

            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Categories WHERE CategoryName = @Name", conn))
            {
                cmd.Parameters.AddWithValue("@Name", category.CategoryName.Trim());
                await conn.OpenAsync();
                int exists = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                if (exists > 0) return BadRequest("A category with this name already exists.");
            }

            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand("dbo.Category_Save", conn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@CategoryName", category.CategoryName.Trim());
                cmd.Parameters.AddWithValue("@Description", (object?)category.Description ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@IsActive", category.IsActive);
                await conn.OpenAsync();
                await cmd.ExecuteNonQueryAsync();
            }
            return Ok("Category created successfully.");
        }

        // 3. EDIT (Admin only)
        [HttpPut("{id}")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> UpdateCategory(int id, [FromBody] Category category)
        {
            if (id != category.CategoryId) return BadRequest("ID mismatch");
            if (!ModelState.IsValid) return BadRequest(ModelState);
            if (string.IsNullOrWhiteSpace(category.CategoryName)) return BadRequest("Category name is required.");

            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;
            using (SqlConnection checkConnection = new SqlConnection(connectionString))
            {
                await checkConnection.OpenAsync();
                using SqlCommand check = new SqlCommand("SELECT COUNT(*) FROM dbo.Categories WHERE CategoryId=@id", checkConnection);
                check.Parameters.Add("@id", SqlDbType.Int).Value = id;
                if (Convert.ToInt32(await check.ExecuteScalarAsync()) == 0) return NotFound("Category not found.");
                using SqlCommand duplicate = new SqlCommand("SELECT COUNT(*) FROM dbo.Categories WHERE CategoryName=@name AND CategoryId<>@id", checkConnection);
                duplicate.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = category.CategoryName.Trim();
                duplicate.Parameters.Add("@id", SqlDbType.Int).Value = id;
                if (Convert.ToInt32(await duplicate.ExecuteScalarAsync()) > 0) return BadRequest("A category with this name already exists.");
            }
            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand("dbo.Category_Save", conn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@CategoryId", category.CategoryId);
                cmd.Parameters.AddWithValue("@CategoryName", category.CategoryName.Trim());
                cmd.Parameters.AddWithValue("@Description", (object?)category.Description ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@IsActive", category.IsActive);
                await conn.OpenAsync();
                await cmd.ExecuteNonQueryAsync();
            }
            return Ok("Category updated successfully.");
        }

        // Delete only categories that are not referenced by products.
        [HttpDelete("{id:int}")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            try
            {
                using SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection"));
                using SqlCommand command = new SqlCommand("DELETE FROM dbo.Categories WHERE CategoryId = @Id", connection);
                command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
                await connection.OpenAsync();
                int rows = await command.ExecuteNonQueryAsync();
                if (rows == 0) return NotFound(new { message = "Category not found." });
                return Ok(new { message = "Category deleted." });
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return Conflict(new { message = "This category contains products and cannot be deleted. Move its products or deactivate the category instead." });
            }
        }

        // 4. ACTIVATE / DEACTIVATE (Admin only)
        [HttpPut("{id}/toggle")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> ToggleCategoryStatus(int id)
        {
            string connectionString = _configuration.GetConnectionString("DefaultConnection")!;
            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand("UPDATE dbo.Categories SET IsActive = ~IsActive WHERE CategoryId = @Id", conn))
            {
                cmd.Parameters.AddWithValue("@Id", id);
                await conn.OpenAsync();
                int rows = await cmd.ExecuteNonQueryAsync();
                if (rows == 0) return NotFound("Category not found.");
            }
            return Ok("Category status updated successfully.");
        }
    }
}
