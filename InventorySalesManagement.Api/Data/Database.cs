using System.Data;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Data;

public class Database
{
    private readonly IConfiguration configuration;

    public Database(IConfiguration configuration)
    {
        this.configuration = configuration;
    }

    // Read this computer's connection string and open SQL Server.
    public SqlConnection OpenConnection()
    {
        string? connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Add your database connection to appsettings.Development.json.");
        }

        SqlConnection connection = new SqlConnection(connectionString);
        connection.Open();
        return connection;
    }

    // Prepare a stored procedure; the controller supplies its parameters.
    public static SqlCommand Procedure(SqlConnection connection, string name)
    {
        SqlCommand command = new SqlCommand(name, connection);
        command.CommandType = CommandType.StoredProcedure;
        return command;
    }
}
