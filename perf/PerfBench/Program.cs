using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: PerfBench <api|browser> [options]");
    return 1;
}

string mode = args[0].ToLowerInvariant();
var opts = ParseArgs(args.Skip(1).ToArray());

if (mode == "api")
{
    return await RunApiLoadAsync(opts);
}
if (mode == "browser")
{
    return await RunBrowserProbeAsync(opts);
}

Console.Error.WriteLine($"Unknown mode '{mode}'. Use 'api' or 'browser'.");
return 1;

static Dictionary<string, string> ParseArgs(string[] args)
{
    var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i].StartsWith("--", StringComparison.Ordinal) && i + 1 < args.Length)
        {
            dict[args[i][2..]] = args[i + 1];
            i++;
        }
    }
    return dict;
}

static string ComputeTotp(string base32Secret)
{
    const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    string cleaned = base32Secret.Trim().Replace("=", "").Replace(" ", "").ToUpperInvariant();
    var bytes = new List<byte>();
    int buffer = 0, bitsLeft = 0;
    foreach (char c in cleaned)
    {
        int val = alphabet.IndexOf(c);
        if (val < 0) throw new FormatException("Invalid Base32 char");
        buffer = (buffer << 5) | val;
        bitsLeft += 5;
        if (bitsLeft >= 8)
        {
            bytes.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
            bitsLeft -= 8;
        }
    }

    long step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
    byte[] counter = BitConverter.GetBytes(step);
    if (BitConverter.IsLittleEndian) Array.Reverse(counter);
    byte[] hash = HMACSHA1.HashData(bytes.ToArray(), counter);
    int offset = hash[^1] & 0x0F;
    int binary =
        ((hash[offset] & 0x7F) << 24) |
        ((hash[offset + 1] & 0xFF) << 16) |
        ((hash[offset + 2] & 0xFF) << 8) |
        (hash[offset + 3] & 0xFF);
    return (binary % 1_000_000).ToString("D6");
}

static async Task<(HttpClient Client, CookieContainer Cookies)> SignInWithMfaAsync(string baseUrl, string userName, string password, string secret)
{
    var cookies = new CookieContainer();
    var handler = new SocketsHttpHandler
    {
        CookieContainer = cookies,
        UseCookies = true,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        MaxConnectionsPerServer = 64
    };
    var client = new HttpClient(handler) { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromSeconds(30) };

    var loginResp = await client.PostAsJsonAsync("/api/auth/login", new { userName, password });
    loginResp.EnsureSuccessStatusCode();
    using var doc = await JsonDocument.ParseAsync(await loginResp.Content.ReadAsStreamAsync());
    string challengeToken = doc.RootElement.GetProperty("challengeToken").GetString()!;
    bool enrolled = doc.RootElement.GetProperty("mfaEnrolled").GetBoolean();
    string resolvedSecret = enrolled ? secret : doc.RootElement.GetProperty("manualEntryKey").GetString()!;
    string code = ComputeTotp(resolvedSecret);
    string endpoint = enrolled ? "/api/auth/mfa/verify" : "/api/auth/mfa/enroll-verify";
    var verifyResp = await client.PostAsJsonAsync(endpoint, new { challengeToken, code });
    verifyResp.EnsureSuccessStatusCode();
    return (client, cookies);
}

static async Task<int> RunApiLoadAsync(Dictionary<string, string> opts)
{
    string baseUrl = opts.GetValueOrDefault("base-url", "http://127.0.0.1:5165");
    string user = opts.GetValueOrDefault("user", "perf_bench_admin");
    string password = opts.GetValueOrDefault("password", "AdminTest!2026");
    string secret = opts.GetValueOrDefault("secret", "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP");
    int concurrency = int.Parse(opts.GetValueOrDefault("concurrency", "20"));
    int durationSec = int.Parse(opts.GetValueOrDefault("duration", "15"));
    int warmupSec = int.Parse(opts.GetValueOrDefault("warmup", "3"));
    string outFile = opts.GetValueOrDefault("out", "perf/results/api_result.json");
    int productsCount = int.Parse(opts.GetValueOrDefault("products", "0"));
    int batchesCount = int.Parse(opts.GetValueOrDefault("batches", "0"));
    int salesCount = int.Parse(opts.GetValueOrDefault("sales", "0"));
    int saleItemsCount = int.Parse(opts.GetValueOrDefault("sale-items", "0"));

    string[] mix =
    [
        "/api/overview/dashboard", "/api/overview/dashboard", "/api/overview/dashboard",
        "/api/overview/dashboard", "/api/overview/dashboard", "/api/overview/dashboard",
        "/api/overview/dashboard", // 35%
        "/api/sales", "/api/sales", "/api/sales", "/api/sales", "/api/sales", // 25%
        "/api/products", "/api/products", "/api/products", "/api/products", "/api/products", // 25%
        "/api/overview/sales-report", "/api/overview/sales-report", "/api/overview/sales-report" // 15%
    ];

    var (client, _) = await SignInWithMfaAsync(baseUrl, user, password, secret);
    using (client)
    {
        var warmEnd = DateTime.UtcNow.AddSeconds(warmupSec);
        while (DateTime.UtcNow < warmEnd)
        {
            foreach (string ep in new[] { "/api/overview/dashboard", "/api/sales", "/api/products", "/api/overview/sales-report" })
            {
                using var r = await client.GetAsync(ep);
                await r.Content.ReadAsByteArrayAsync();
            }
        }

        var samples = new ConcurrentBag<Sample>();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(durationSec));
        var swTotal = Stopwatch.StartNew();

        var tasks = Enumerable.Range(0, concurrency).Select(workerId => Task.Run(async () =>
        {
            int idx = workerId;
            while (!cts.IsCancellationRequested)
            {
                string ep = mix[idx % mix.Length];
                idx++;
                var sw = Stopwatch.StartNew();
                try
                {
                    using var resp = await client.GetAsync(ep, cts.Token);
                    await resp.Content.ReadAsByteArrayAsync(cts.Token);
                    sw.Stop();
                    samples.Add(new Sample(ep, sw.Elapsed.TotalMilliseconds, (int)resp.StatusCode, !resp.IsSuccessStatusCode));
                }
                catch (OperationCanceledException) when (cts.IsCancellationRequested)
                {
                    break;
                }
                catch
                {
                    sw.Stop();
                    samples.Add(new Sample(ep, sw.Elapsed.TotalMilliseconds, 0, true));
                }
            }
        })).ToArray();

        await Task.WhenAll(tasks);
        swTotal.Stop();

        var all = samples.ToList();
        var payload = new
        {
            timestampUtc = DateTime.UtcNow,
            baseUrl,
            concurrency,
            durationSeconds = Math.Round(swTotal.Elapsed.TotalSeconds, 2),
            warmupSeconds = warmupSec,
            environment = new
            {
                os = Environment.OSVersion.VersionString,
                dotnetRuntime = RuntimeInformation.FrameworkDescription,
                processorCount = Environment.ProcessorCount,
                datasetSize = new
                {
                    products = productsCount,
                    stockBatches = batchesCount,
                    sales = salesCount,
                    saleItems = saleItemsCount
                }
            },
            requestMix = new Dictionary<string, string>
            {
                ["/api/overview/dashboard"] = "35%",
                ["/api/sales"] = "25%",
                ["/api/products"] = "25%",
                ["/api/overview/sales-report"] = "15%"
            },
            overall = Summarize(all, swTotal.Elapsed.TotalSeconds),
            byEndpoint = all.GroupBy(s => s.Endpoint)
                .OrderBy(g => g.Key)
                .ToDictionary(g => g.Key, g => Summarize(g.ToList(), swTotal.Elapsed.TotalSeconds))
        };

        string? dir = Path.GetDirectoryName(outFile);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(outFile, json);
        Console.WriteLine(json);
    }

    return 0;
}

static async Task<int> RunBrowserProbeAsync(Dictionary<string, string> opts)
{
    string baseUrl = opts.GetValueOrDefault("base-url", "http://127.0.0.1:5165");
    string wsUrl = opts["ws-url"];
    string user = opts.GetValueOrDefault("user", "perf_bench_admin");
    string password = opts.GetValueOrDefault("password", "AdminTest!2026");
    string secret = opts.GetValueOrDefault("secret", "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP");
    int runs = int.Parse(opts.GetValueOrDefault("runs", "3"));
    string outFile = opts.GetValueOrDefault("out", "perf/results/browser_result.json");

    var (client, cookies) = await SignInWithMfaAsync(baseUrl, user, password, secret);
    string? sessionCookie = null;
    foreach (Cookie c in cookies.GetCookies(new Uri(baseUrl)))
    {
        if (c.Name == "InventoryGroup.Session") sessionCookie = c.Value;
    }
    client.Dispose();
    if (string.IsNullOrEmpty(sessionCookie)) throw new InvalidOperationException("Missing session cookie.");

    using var ws = new ClientWebSocket();
    await ws.ConnectAsync(new Uri(wsUrl), CancellationToken.None);

    int nextId = 1;
    async Task<JsonDocument> SendAsync(string method, object? @params = null)
    {
        int id = nextId++;
        string json = JsonSerializer.Serialize(new { id, method, @params = @params ?? new { } });
        await ws.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, CancellationToken.None);
        var buf = new byte[65536];
        while (true)
        {
            using var ms = new MemoryStream();
            WebSocketReceiveResult res;
            do
            {
                res = await ws.ReceiveAsync(buf, CancellationToken.None);
                ms.Write(buf, 0, res.Count);
            } while (!res.EndOfMessage);

            var doc = JsonDocument.Parse(ms.ToArray());
            if (doc.RootElement.TryGetProperty("id", out var msgId) && msgId.GetInt32() == id)
                return doc;
            doc.Dispose();
        }
    }

    await SendAsync("Network.enable");
    await SendAsync("Page.enable");
    await SendAsync("Runtime.enable");
    await SendAsync("Network.setCookie", new
    {
        name = "InventoryGroup.Session",
        value = sessionCookie,
        url = baseUrl,
        httpOnly = true,
        sameSite = "Strict"
    });

    var runResults = new List<object>();

    async Task<string?> ReceiveOneMessageAsync()
    {
        var buf = new byte[65536];
        using var ms = new MemoryStream();
        WebSocketReceiveResult res;
        do
        {
            res = await ws.ReceiveAsync(buf, CancellationToken.None);
            ms.Write(buf, 0, res.Count);
        } while (!res.EndOfMessage);
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    Task<string?>? pendingMsgTask = null;

    for (int r = 1; r <= runs; r++)
    {
        var urls = new List<string>();
        long totalEncodedBytes = 0;
        int cachedRequests = 0;
        double dclMs = 0, loadMs = 0, dashboardReadyMs = 0;
        bool loadDone = false;
        int evalId = 0;
        bool evalRequested = false;

        var sw = Stopwatch.StartNew();
        // Note: SendAsync reads directly until id match; ensure no pendingMsgTask before SendAsync
        pendingMsgTask = null;
        await SendAsync("Page.navigate", new { url = baseUrl + "/" });

        var deadline = DateTime.UtcNow.AddSeconds(12);
        DateTime? drainUntil = null;
        while (DateTime.UtcNow < deadline && (drainUntil == null || DateTime.UtcNow < drainUntil.Value))
        {
            pendingMsgTask ??= ReceiveOneMessageAsync();
            var completed = await Task.WhenAny(pendingMsgTask, Task.Delay(100));
            if (completed != pendingMsgTask)
            {
                if (loadDone && !evalRequested && drainUntil == null)
                {
                    evalId = nextId++;
                    evalRequested = true;
                    string checkJs = "(() => { const el = document.getElementById('today-sales'); return Boolean(el && el.textContent && el.textContent !== '—'); })()";
                    string cmd = JsonSerializer.Serialize(new { id = evalId, method = "Runtime.evaluate", @params = new { expression = checkJs, returnByValue = true } });
                    await ws.SendAsync(Encoding.UTF8.GetBytes(cmd), WebSocketMessageType.Text, true, CancellationToken.None);
                }
                continue;
            }

            string? rawMsg = await pendingMsgTask;
            pendingMsgTask = null;
            if (string.IsNullOrEmpty(rawMsg)) continue;

            using var doc = JsonDocument.Parse(rawMsg);
            if (doc.RootElement.TryGetProperty("method", out var mProp))
            {
                string m = mProp.GetString() ?? "";
                if (m == "Network.requestWillBeSent")
                {
                    string u = doc.RootElement.GetProperty("params").GetProperty("request").GetProperty("url").GetString() ?? "";
                    urls.Add(u);
                }
                else if (m == "Network.requestServedFromCache")
                {
                    cachedRequests++;
                }
                else if (m == "Network.loadingFinished")
                {
                    totalEncodedBytes += (long)doc.RootElement.GetProperty("params").GetProperty("encodedDataLength").GetDouble();
                }
                else if (m == "Page.domContentEventFired" && dclMs == 0)
                {
                    dclMs = sw.Elapsed.TotalMilliseconds;
                }
                else if (m == "Page.loadEventFired" && !loadDone)
                {
                    loadMs = sw.Elapsed.TotalMilliseconds;
                    loadDone = true;
                }
            }
            else if (evalId > 0 && doc.RootElement.TryGetProperty("id", out var idProp) && idProp.GetInt32() == evalId)
            {
                bool ready = doc.RootElement.GetProperty("result").GetProperty("result").GetProperty("value").GetBoolean();
                if (ready && drainUntil == null)
                {
                    dashboardReadyMs = sw.Elapsed.TotalMilliseconds;
                    drainUntil = DateTime.UtcNow.AddMilliseconds(350);
                }
                evalRequested = false;
            }
        }

        // Wait cleanly for any in-flight receive so next SendAsync doesn't race on ReceiveAsync
        if (pendingMsgTask != null)
        {
            await Task.WhenAny(pendingMsgTask, Task.Delay(200));
            if (pendingMsgTask.IsCompleted) pendingMsgTask = null;
        }

        int authMeCalls = urls.Count(u => u.EndsWith("/api/auth/me", StringComparison.OrdinalIgnoreCase));
        int dashboardCalls = urls.Count(u => u.Contains("/api/overview/dashboard", StringComparison.OrdinalIgnoreCase));
        int staticLibCalls = urls.Count(u => u.Contains("/lib/", StringComparison.OrdinalIgnoreCase));

        runResults.Add(new
        {
            run = r,
            cacheState = r == 1 ? "cold" : "warm",
            totalNetworkRequests = urls.Count,
            cachedFromBrowserCount = cachedRequests,
            transferredBytes = totalEncodedBytes,
            authMeRequestCount = authMeCalls,
            dashboardRequestCount = dashboardCalls,
            staticLibRequestCount = staticLibCalls,
            domContentLoadedMs = Math.Round(dclMs, 2),
            loadEventMs = Math.Round(loadMs, 2),
            dashboardReadyMs = Math.Round(dashboardReadyMs, 2)
        });
    }

    string? dir = Path.GetDirectoryName(outFile);
    if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
    string outputJson = JsonSerializer.Serialize(new { timestampUtc = DateTime.UtcNow, baseUrl, runs = runResults }, new JsonSerializerOptions { WriteIndented = true });
    await File.WriteAllTextAsync(outFile, outputJson);
    Console.WriteLine(outputJson);
    return 0;
}

static object Summarize(List<Sample> items, double elapsedSeconds)
{
    if (items.Count == 0)
        return new { totalRequests = 0, rps = 0.0, errorCount = 0, errorRatePercent = 0.0, minMs = 0.0, meanMs = 0.0, p50Ms = 0.0, p95Ms = 0.0, p99Ms = 0.0, maxMs = 0.0 };

    double[] sorted = items.Select(x => x.LatencyMs).OrderBy(x => x).ToArray();
    int errors = items.Count(x => x.IsError);
    return new
    {
        totalRequests = items.Count,
        rps = Math.Round(items.Count / elapsedSeconds, 2),
        errorCount = errors,
        errorRatePercent = Math.Round(errors * 100.0 / items.Count, 2),
        minMs = Math.Round(sorted[0], 2),
        meanMs = Math.Round(sorted.Average(), 2),
        p50Ms = Math.Round(Percentile(sorted, 0.50), 2),
        p95Ms = Math.Round(Percentile(sorted, 0.95), 2),
        p99Ms = Math.Round(Percentile(sorted, 0.99), 2),
        maxMs = Math.Round(sorted[^1], 2)
    };
}

static double Percentile(double[] sorted, double p)
{
    if (sorted.Length == 0) return 0;
    double idx = (sorted.Length - 1) * p;
    int lo = (int)Math.Floor(idx);
    int hi = (int)Math.Ceiling(idx);
    if (lo == hi) return sorted[lo];
    return sorted[lo] + (sorted[hi] - sorted[lo]) * (idx - lo);
}

sealed record Sample(string Endpoint, double LatencyMs, int StatusCode, bool IsError);
