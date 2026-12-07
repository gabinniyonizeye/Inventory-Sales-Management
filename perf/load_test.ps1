param(
    [string]$BaseUrl = "http://127.0.0.1:5165",
    [int]$Concurrency = 20,
    [int]$DurationSeconds = 15,
    [int]$WarmupSeconds = 3,
    [string]$SqlServer = "(localdb)\MSSQLLocalDB",
    [string]$Database = "InventorySalesDB",
    [string]$OutFile = "perf/results/baseline_api.json"
)

$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$benchUser = "perf_bench_admin"
$benchPass = "AdminTest!2026"
$benchSecret = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP"

$setupSql = @"
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserName = N'$benchUser')
BEGIN
    DECLARE @ExistingHash nvarchar(500) = (SELECT TOP 1 PasswordHash FROM dbo.Users WHERE UserName = N'admin');
    INSERT INTO dbo.Users (FullName, UserName, PasswordHash, Role, IsActive, TotpSecret, TotpEnabled)
    VALUES (N'Perf Benchmark Admin', N'$benchUser', @ExistingHash, N'Administrator', 1, N'$benchSecret', 1);
END
ELSE
BEGIN
    UPDATE dbo.Users
    SET TotpSecret = N'$benchSecret', TotpEnabled = 1, LastTotpStep = NULL, IsActive = 1
    WHERE UserName = N'$benchUser';
END;
"@
sqlcmd -S $SqlServer -d $Database -Q $setupSql | Out-Null

$countsRaw = sqlcmd -S $SqlServer -d $Database -h -1 -W -Q "SET NOCOUNT ON; SELECT CONCAT((SELECT COUNT(*) FROM dbo.Products), ',', (SELECT COUNT(*) FROM dbo.StockBatches), ',', (SELECT COUNT(*) FROM dbo.Sales), ',', (SELECT COUNT(*) FROM dbo.SaleItems));"
$parts = ($countsRaw | Out-String).Trim().Split(',')

dotnet run --project "perf/PerfBench/PerfBench.csproj" -c Release -- api `
    --base-url $BaseUrl `
    --user $benchUser `
    --password $benchPass `
    --secret $benchSecret `
    --concurrency $Concurrency `
    --duration $DurationSeconds `
    --warmup $WarmupSeconds `
    --products $parts[0] `
    --batches $parts[1] `
    --sales $parts[2] `
    --sale-items $parts[3] `
    --out $OutFile
