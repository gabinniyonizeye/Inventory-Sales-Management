using System.Data;
using System.Security.Claims;
using InventorySalesManagement.Api.Data;
using InventorySalesManagement.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Controllers;

// Supplier management: list, search, create, edit, and activate/deactivate suppliers.
// Administrator only.
[ApiController]
[Route("api/suppliers")]
[Authorize(Roles = "Administrator")]
public class SuppliersController : ControllerBase
{
    private readonly IConfiguration configuration;

    public SuppliersController(IConfiguration configuration)
    {
        this.configuration = configuration;
    }

    // GET /api/suppliers
    // Search and list suppliers. Query parameter: search (optional)
    [HttpGet]
    public IActionResult GetAll([FromQuery] string? search = null)
    {
        List<object> suppliers = new List<object>();

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.Supplier_GetAll");
            command.Parameters.Add("@SearchTerm", SqlDbType.NVarChar, 150).Value = 
                string.IsNullOrWhiteSpace(search) ? DBNull.Value : (object)search.Trim();

            using SqlDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                suppliers.Add(new
                {
                    supplierId = Convert.ToInt32(reader["SupplierId"]),
                    supplierName = Convert.ToString(reader["SupplierName"]),
                    phone = reader["Phone"] == DBNull.Value ? null : Convert.ToString(reader["Phone"]),
                    email = reader["Email"] == DBNull.Value ? null : Convert.ToString(reader["Email"]),
                    address = reader["Address"] == DBNull.Value ? null : Convert.ToString(reader["Address"]),
                    isActive = (bool)reader["IsActive"],
                    createdAt = Convert.ToDateTime(reader["CreatedAt"])
                });
            }

            return Ok(suppliers);
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }

    // GET /api/suppliers/{id}
    // Get supplier details by ID
    [HttpGet("{id}")]
    public IActionResult GetById(int id)
    {
        if (id <= 0)
            return BadRequest(new { message = "Invalid supplier ID." });

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.Supplier_GetById");
            command.Parameters.Add("@SupplierId", SqlDbType.Int).Value = id;

            using SqlDataReader reader = command.ExecuteReader();
            if (reader.Read())
            {
                return Ok(new
                {
                    supplierId = Convert.ToInt32(reader["SupplierId"]),
                    supplierName = Convert.ToString(reader["SupplierName"]),
                    phone = reader["Phone"] == DBNull.Value ? null : Convert.ToString(reader["Phone"]),
                    email = reader["Email"] == DBNull.Value ? null : Convert.ToString(reader["Email"]),
                    address = reader["Address"] == DBNull.Value ? null : Convert.ToString(reader["Address"]),
                    isActive = (bool)reader["IsActive"],
                    createdAt = Convert.ToDateTime(reader["CreatedAt"])
                });
            }

            return NotFound(new { message = "Supplier not found." });
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }

    // POST /api/suppliers
    // Create a new supplier
    [HttpPost]
    public IActionResult Create([FromBody] Supplier request)
    {
        // Validate request
        if (request == null)
            return BadRequest(new { message = "Supplier data is required." });

        if (string.IsNullOrWhiteSpace(request.SupplierName))
            return BadRequest(new { message = "Supplier name is required." });

        if (request.SupplierName.Length > 150)
            return BadRequest(new { message = "Supplier name cannot exceed 150 characters." });

        if (!string.IsNullOrEmpty(request.Email) && !IsValidEmail(request.Email))
            return BadRequest(new { message = "Enter a valid email address." });

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.Supplier_Save");

            command.Parameters.Add("@SupplierId", SqlDbType.Int).Value = DBNull.Value;
            command.Parameters.Add("@SupplierName", SqlDbType.NVarChar, 150).Value = 
                request.SupplierName.Trim();
            command.Parameters.Add("@Phone", SqlDbType.NVarChar, 30).Value = 
                string.IsNullOrWhiteSpace(request.Phone) ? DBNull.Value : (object)request.Phone.Trim();
            command.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = 
                string.IsNullOrWhiteSpace(request.Email) ? DBNull.Value : (object)request.Email.Trim();
            command.Parameters.Add("@Address", SqlDbType.NVarChar, 250).Value = 
                string.IsNullOrWhiteSpace(request.Address) ? DBNull.Value : (object)request.Address.Trim();

            command.Parameters.Add("@IsActive", SqlDbType.Bit).Value = request.IsActive;

            SqlParameter supplierId = command.Parameters.Add("@NewSupplierId", SqlDbType.Int);
            supplierId.Direction = ParameterDirection.Output;

            command.ExecuteNonQuery();

            if (supplierId.Value != DBNull.Value && int.TryParse(supplierId.Value.ToString(), out int newId))
            {
                return CreatedAtAction(nameof(GetById), new { id = newId }, 
                    new { message = "Supplier created successfully.", supplierId = newId });
            }

            return BadRequest(new { message = "Failed to create supplier." });
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }

    // PUT /api/suppliers/{id}
    // Edit an existing supplier
    [HttpPut("{id}")]
    public IActionResult Update(int id, [FromBody] Supplier request)
    {
        if (id <= 0)
            return BadRequest(new { message = "Invalid supplier ID." });

        if (request == null)
            return BadRequest(new { message = "Supplier data is required." });

        if (string.IsNullOrWhiteSpace(request.SupplierName))
            return BadRequest(new { message = "Supplier name is required." });

        if (request.SupplierName.Length > 150)
            return BadRequest(new { message = "Supplier name cannot exceed 150 characters." });

        if (!string.IsNullOrEmpty(request.Email) && !IsValidEmail(request.Email))
            return BadRequest(new { message = "Enter a valid email address." });

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();
            using SqlCommand command = Database.Procedure(connection, "dbo.Supplier_Save");

            command.Parameters.Add("@SupplierId", SqlDbType.Int).Value = id;
            command.Parameters.Add("@SupplierName", SqlDbType.NVarChar, 150).Value = 
                request.SupplierName.Trim();
            command.Parameters.Add("@Phone", SqlDbType.NVarChar, 30).Value = 
                string.IsNullOrWhiteSpace(request.Phone) ? DBNull.Value : (object)request.Phone.Trim();
            command.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = 
                string.IsNullOrWhiteSpace(request.Email) ? DBNull.Value : (object)request.Email.Trim();
            command.Parameters.Add("@Address", SqlDbType.NVarChar, 250).Value = 
                string.IsNullOrWhiteSpace(request.Address) ? DBNull.Value : (object)request.Address.Trim();

            command.Parameters.Add("@IsActive", SqlDbType.Bit).Value = request.IsActive;

            command.Parameters.Add("@NewSupplierId", SqlDbType.Int).Direction = ParameterDirection.Output;

            command.ExecuteNonQuery();
            return Ok(new { message = "Supplier updated successfully." });
        }
        catch (SqlException ex) when (ex.Number == 50012)
        {
            return NotFound(new { message = "Supplier not found." });
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The supplier could not be updated." });
        }
    }

    // PUT /api/suppliers/{id}/toggle-status
    // Activate or deactivate a supplier
    [HttpPut("{id}/toggle-status")]
    public IActionResult ToggleStatus(int id)
    {
        if (id <= 0)
            return BadRequest(new { message = "Invalid supplier ID." });

        try
        {
            Database database = new Database(configuration);
            using SqlConnection connection = database.OpenConnection();

            // First, get the current status
            using SqlCommand getCommand = Database.Procedure(connection, "dbo.Supplier_GetById");
            getCommand.Parameters.Add("@SupplierId", SqlDbType.Int).Value = id;

            using SqlDataReader reader = getCommand.ExecuteReader();

            if (!reader.Read())
                return NotFound(new { message = "Supplier not found." });

            bool currentStatus = (bool)reader["IsActive"];
            string supplierName = Convert.ToString(reader["SupplierName"]) ?? string.Empty;
            string? phone = reader["Phone"] == DBNull.Value ? null : Convert.ToString(reader["Phone"]);
            string? email = reader["Email"] == DBNull.Value ? null : Convert.ToString(reader["Email"]);
            string? address = reader["Address"] == DBNull.Value ? null : Convert.ToString(reader["Address"]);

            reader.Close();

            // Now update the status
            using SqlCommand updateCommand = Database.Procedure(connection, "dbo.Supplier_Save");
            updateCommand.Parameters.Add("@SupplierId", SqlDbType.Int).Value = id;
            updateCommand.Parameters.Add("@SupplierName", SqlDbType.NVarChar, 150).Value = supplierName;
            updateCommand.Parameters.Add("@Phone", SqlDbType.NVarChar, 30).Value = 
                string.IsNullOrWhiteSpace(phone) ? DBNull.Value : (object)phone;
            updateCommand.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = 
                string.IsNullOrWhiteSpace(email) ? DBNull.Value : (object)email;
            updateCommand.Parameters.Add("@Address", SqlDbType.NVarChar, 250).Value = 
                string.IsNullOrWhiteSpace(address) ? DBNull.Value : (object)address;
            updateCommand.Parameters.Add("@IsActive", SqlDbType.Bit).Value = !currentStatus;

            updateCommand.ExecuteNonQuery();

            string newStatus = !currentStatus ? "activated" : "deactivated";
            return Ok(new { message = $"Supplier {newStatus} successfully.", isActive = !currentStatus });
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The database request failed. Please try again." });
        }
    }

    // Delete only suppliers without linked receipts or other dependent records.
    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        if (id <= 0)
            return BadRequest(new { message = "Invalid supplier ID." });

        try
        {
            using SqlConnection connection = new Database(configuration).OpenConnection();
            using SqlCommand command = new SqlCommand("DELETE FROM dbo.Suppliers WHERE SupplierId = @SupplierId", connection);
            command.Parameters.Add("@SupplierId", SqlDbType.Int).Value = id;
            if (command.ExecuteNonQuery() == 0)
                return NotFound(new { message = "Supplier not found." });

            return Ok(new { message = "Supplier deleted." });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return Conflict(new { message = "This supplier is linked to existing records and cannot be deleted. You can deactivate it instead." });
        }
        catch (SqlException)
        {
            return StatusCode(500, new { message = "The supplier could not be deleted. Please try again." });
        }
    }

    private bool IsValidEmail(string email)
    {
        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return addr.Address == email;
        }
        catch
        {
            return false;
        }
    }
}
