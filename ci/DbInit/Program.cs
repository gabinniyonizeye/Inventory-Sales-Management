using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: DbInit <connectionString> <scriptsDirectory> [--existing-db]");
    return 1;
}

string inputConnStr = args[0];
string scriptsDir = args[1];
bool existingDbMode = args.Skip(2).Any(a => a.Equals("--existing-db", StringComparison.OrdinalIgnoreCase));

string[] orderedScripts =
[
    "01_CreateDatabase.sql",
    "02_StoredProcedures.sql",
    "05_TestUsers.sql",
    "07_UserProcedures.sql",
    "08_Products_Categories_Procedures.sql",
    "09_Suppliers_Stock_Procedures.sql",
    "10_Sales_Dashboard_Reports.sql",
    "10_AiAssistant_Audit_Table.sql",
    "11_FinancialOverview.sql",
    "12_SupplierSaveOutput.sql",
    "13_CancelTransactions.sql",
    "14_CancelStockBatch.sql",
    "15_ProductDeleteWithHistory.sql",
    "16_TotpMfa.sql",
    "17_PerformanceOptimization.sql",
    "18_EnterpriseMultiBranch.sql",
    "03_SampleData.sql"
];

await WaitForSqlServerAsync(inputConnStr);

var dbBuilder = new SqlConnectionStringBuilder(inputConnStr);
if (!existingDbMode || string.IsNullOrWhiteSpace(dbBuilder.InitialCatalog) || dbBuilder.InitialCatalog.Equals("master", StringComparison.OrdinalIgnoreCase))
{
    dbBuilder.InitialCatalog = "InventorySalesDB";
}

foreach (string file in orderedScripts)
{
    string fullPath = Path.Combine(scriptsDir, file);
    if (!File.Exists(fullPath))
    {
        Console.Error.WriteLine($"Missing required SQL script: {fullPath}");
        return 1;
    }

    string connStr = (!existingDbMode && file == "01_CreateDatabase.sql")
        ? inputConnStr
        : dbBuilder.ConnectionString;

    Console.WriteLine($"Applying {file}...");
    string sql = await File.ReadAllTextAsync(fullPath);
    string[] batches = Regex.Split(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    await using var conn = new SqlConnection(connStr);
    await conn.OpenAsync();
    foreach (string batch in batches)
    {
        string trimmed = batch.Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) continue;

        if (existingDbMode)
        {
            if (trimmed.Contains("CREATE DATABASE InventorySalesDB", StringComparison.OrdinalIgnoreCase))
                continue;
            trimmed = Regex.Replace(trimmed, @"^\s*USE\s+InventorySalesDB\s*;?\s*$", "", RegexOptions.Multiline | RegexOptions.IgnoreCase).Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) continue;
        }

        await using var cmd = new SqlCommand(trimmed, conn) { CommandTimeout = 120 };
        await cmd.ExecuteNonQueryAsync();
    }
}

Console.WriteLine("All InventorySalesDB scripts applied successfully.");
return 0;

static async Task WaitForSqlServerAsync(string connStr)
{
    for (int i = 1; i <= 30; i++)
    {
        try
        {
            await using var conn = new SqlConnection(connStr);
            await conn.OpenAsync();
            return;
        }
        catch (Exception ex) when (i < 30)
        {
            Console.WriteLine($"Waiting for SQL Server ({i}/30): {ex.Message}");
            await Task.Delay(2000);
        }
    }
}
