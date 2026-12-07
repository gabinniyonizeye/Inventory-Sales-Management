param(
    [string]$BaseUrl = "http://127.0.0.1:5165",
    [string]$SqlServer = "(localdb)\MSSQLLocalDB",
    [string]$Database = "InventorySalesDB",
    [string]$OutFile = "perf/results/baseline_browser.json",
    [int]$Runs = 3
)

$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$candidates = @(
    "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
    "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe",
    "$env:LocalAppData\Google\Chrome\Application\chrome.exe",
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
    "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
    "$env:LocalAppData\Microsoft\Edge\Application\msedge.exe"
)
$edgePath = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edgePath) {
    throw "Neither Google Chrome nor Microsoft Edge was found."
}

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

$profileDir = Join-Path $env:TEMP ("edge-cdp-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $profileDir | Out-Null
$cdpPort = 9229
$proc = Start-Process -FilePath $edgePath -ArgumentList "--headless=new","--disable-gpu","--remote-debugging-port=$cdpPort","--user-data-dir=`"$profileDir`"","about:blank" -PassThru

try {
    $targets = $null
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Milliseconds 300
        try {
            $targets = Invoke-RestMethod -Uri "http://127.0.0.1:$cdpPort/json/list"
            if ($targets -and $targets.Count -gt 0) { break }
        } catch {}
    }
    $pageTarget = $targets | Where-Object { $_.type -eq "page" } | Select-Object -First 1
    if (-not $pageTarget) { throw "No CDP page target found." }

    dotnet run --project "perf/PerfBench/PerfBench.csproj" -c Release -- browser `
        --base-url $BaseUrl `
        --ws-url $pageTarget.webSocketDebuggerUrl `
        --user $benchUser `
        --password $benchPass `
        --secret $benchSecret `
        --runs $Runs `
        --out $OutFile
}
finally {
    if ($proc -and -not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 300
    Remove-Item -Path $profileDir -Recurse -Force -ErrorAction SilentlyContinue
}
