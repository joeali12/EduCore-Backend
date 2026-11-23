using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

var options = LoadOptions.Parse(args);
var cookies = new CookieContainer();
using var handler = new SocketsHttpHandler
{
    CookieContainer = cookies,
    UseCookies = true,
    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    MaxConnectionsPerServer = options.Concurrency
};
using var client = new HttpClient(handler) { BaseAddress = options.BaseUri, Timeout = TimeSpan.FromSeconds(15) };

var login = await client.PostAsJsonAsync("/api/v1/auth/login", new
{
    email = options.Email,
    password = options.Password
});
if (!login.IsSuccessStatusCode)
{
    Console.Error.WriteLine($"Login failed: HTTP {(int)login.StatusCode}. Check API availability and the seeded local account.");
    return 2;
}

var csrfCookie = cookies.GetCookies(options.BaseUri).Cast<Cookie>()
    .FirstOrDefault(cookie => cookie.Name.Contains("csrf", StringComparison.OrdinalIgnoreCase));
if (csrfCookie is null)
{
    await client.GetAsync("/api/v1/auth/csrf");
    csrfCookie = cookies.GetCookies(options.BaseUri).Cast<Cookie>()
        .FirstOrDefault(cookie => cookie.Name.Contains("csrf", StringComparison.OrdinalIgnoreCase));
}
if (csrfCookie is null)
{
    Console.Error.WriteLine("Could not find the CSRF cookie after login.");
    return 2;
}

Console.WriteLine($"Authenticated. Target={options.Rps} RPS, duration={options.Duration.TotalSeconds:0}s, concurrency={options.Concurrency}.");
var results = new ConcurrentBag<Sample>();
var start = Stopwatch.GetTimestamp();
var durationTicks = options.Duration.TotalSeconds * Stopwatch.Frequency;
var requestNo = 0L;
var running = 0;
var maxObservedConcurrency = 0;
var rejectedForConcurrency = 0L;
var tasks = new List<Task>();
var nextReport = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 10;

while (Stopwatch.GetTimestamp() - start < durationTicks)
{
    var elapsedTicks = Stopwatch.GetTimestamp() - start;
    var desired = (long)(elapsedTicks * options.Rps / Stopwatch.Frequency);
    while (Interlocked.Read(ref requestNo) < desired)
    {
        var index = Interlocked.Increment(ref requestNo) - 1;
        if (Interlocked.Increment(ref running) > options.Concurrency)
        {
            Interlocked.Decrement(ref running);
            Interlocked.Increment(ref rejectedForConcurrency);
            continue;
        }

        var inFlight = Volatile.Read(ref running);
        int previous;
        do { previous = maxObservedConcurrency; }
        while (inFlight > previous && Interlocked.CompareExchange(ref maxObservedConcurrency, inFlight, previous) != previous);
        tasks.Add(ExecuteOne(index));
    }

    if (Stopwatch.GetTimestamp() >= nextReport)
    {
        Console.WriteLine($"Progress: {requestNo} scheduled, {results.Count} completed, {running} in flight.");
        tasks.RemoveAll(task => task.IsCompleted);
        nextReport += Stopwatch.Frequency * 10;
    }
    await Task.Delay(1);
}

await Task.WhenAll(tasks);
var elapsed = Stopwatch.GetElapsedTime(start);
var ordered = results.Select(x => x.Milliseconds).Order().ToArray();
var counts = results.GroupBy(x => x.StatusCode).OrderBy(x => x.Key)
    .ToDictionary(x => x.Key.ToString(), x => x.Count());
var technicalErrors = results.Count(x => x.StatusCode >= 500 || x.StatusCode == 0);
var httpErrors = results.Count(x => x.StatusCode < 200 || x.StatusCode >= 300);
var report = new
{
    startedUtc = DateTimeOffset.UtcNow - elapsed,
    durationSeconds = Math.Round(elapsed.TotalSeconds, 2),
    targetRps = options.Rps,
    achievedRps = Math.Round(results.Count / elapsed.TotalSeconds, 2),
    scheduledRequests = requestNo,
    completedRequests = results.Count,
    readRequests = results.Count(x => !x.IsWrite),
    writeRequests = results.Count(x => x.IsWrite),
    readPercent = Percent(results.Count(x => !x.IsWrite), results.Count),
    writePercent = Percent(results.Count(x => x.IsWrite), results.Count),
    p50Ms = Percentile(ordered, .50),
    p95Ms = Percentile(ordered, .95),
    p99Ms = Percentile(ordered, .99),
    httpErrorRatePercent = Percent(httpErrors, results.Count),
    technicalErrorRatePercent = Percent(technicalErrors, results.Count),
    httpStatusCounts = counts,
    concurrencyLimit = options.Concurrency,
    maxObservedConcurrency,
    droppedForConcurrency = rejectedForConcurrency
};
var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
Console.WriteLine(json);
Directory.CreateDirectory(options.OutputDirectory);
var output = Path.Combine(options.OutputDirectory, $"load-test-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.json");
await File.WriteAllTextAsync(output, json + Environment.NewLine);
var rawOutput = Path.ChangeExtension(output, ".csv");
await using (var writer = new StreamWriter(rawOutput, false, Encoding.UTF8))
{
    await writer.WriteLineAsync("status_code,latency_ms,is_write");
    foreach (var sample in results)
    {
        await writer.WriteLineAsync($"{sample.StatusCode},{sample.Milliseconds:F2},{sample.IsWrite}");
    }
}
Console.WriteLine($"Saved summary: {output}");
Console.WriteLine($"Saved per-request samples: {rawOutput}");
return 0;

async Task ExecuteOne(long index)
{
    var isWrite = index % 5 == 4;
    var path = isWrite ? "/api/v1/attendance/" : ReadPath(index);
    using var request = new HttpRequestMessage(isWrite ? HttpMethod.Post : HttpMethod.Get, path);
    if (isWrite)
    {
        var (studentId, sessionId) = SyntheticIds.AttendancePair((int)(index / 5));
        request.Headers.Add("X-CSRF-Token", csrfCookie!.Value);
        request.Content = JsonContent.Create(new
        {
            classSessionId = sessionId,
            entries = new[] { new { studentId, status = "Present", notes = "Load test" } }
        });
    }

    var timer = Stopwatch.StartNew();
    var status = 0;
    try
    {
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        status = (int)response.StatusCode;
        await response.Content.CopyToAsync(Stream.Null);
    }
    catch
    {
        status = 0;
    }
    finally
    {
        timer.Stop();
        results.Add(new Sample(status, timer.Elapsed.TotalMilliseconds, isWrite));
        Interlocked.Decrement(ref running);
    }
}

string ReadPath(long index) => ((index / 5) % 4) switch
{
    0 => "/api/v1/students/?limit=50",
    1 => "/api/v1/groups/?limit=50",
    2 => "/api/v1/reports/dashboard",
    _ => "/api/v1/reports/payments"
};

static double Percent(int count, int total) => total == 0 ? 0 : Math.Round(count * 100d / total, 3);
static double Percentile(double[] values, double percentile) => values.Length == 0
    ? 0
    : Math.Round(values[Math.Clamp((int)Math.Ceiling(percentile * values.Length) - 1, 0, values.Length - 1)], 2);

sealed record Sample(int StatusCode, double Milliseconds, bool IsWrite);

sealed class LoadOptions
{
    public Uri BaseUri { get; private init; } = new("http://localhost:8082");
    public int Rps { get; private init; } = 200;
    public TimeSpan Duration { get; private init; } = TimeSpan.FromMinutes(30);
    public int Concurrency { get; private init; } = 500;
    public string Email { get; private init; } = "load-owner-a@example.invalid";
    public string Password { get; private init; } = "EduCoreLocalTest!2026";
    public string OutputDirectory { get; private init; } = "artifacts/performance";

    public static LoadOptions Parse(string[] args)
    {
        var values = args.Chunk(2).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1], StringComparer.OrdinalIgnoreCase);
        return new LoadOptions
        {
            BaseUri = new Uri(values.GetValueOrDefault("--base-url", "http://localhost:8082")),
            Rps = int.Parse(values.GetValueOrDefault("--rps", "200")),
            Duration = TimeSpan.FromSeconds(int.Parse(values.GetValueOrDefault("--seconds", "1800"))),
            Concurrency = int.Parse(values.GetValueOrDefault("--concurrency", "500")),
            Email = values.GetValueOrDefault("--email", "load-owner-a@example.invalid"),
            Password = Environment.GetEnvironmentVariable("EDUCORE_LOADTEST_PASSWORD") ?? "EduCoreLocalTest!2026",
            OutputDirectory = values.GetValueOrDefault("--output", "artifacts/performance")
        };
    }
}

static class SyntheticIds
{
    private static readonly string TenantId = "11111111-1111-4111-8111-111111111111";

    public static (string StudentId, string SessionId) AttendancePair(int ordinal)
    {
        var studentNo = ordinal % 45000 + 1;
        var groupNo = (studentNo + 49) / 50;
        var groupId = Md5Uuid($"educore-load-group-{TenantId}-{groupNo}");
        var studentId = Md5Uuid($"educore-load-student-{TenantId}-{studentNo}");
        var sessionId = Md5Uuid($"educore-load-session-{groupId}-{ordinal % 4 + 1}");
        return (studentId, sessionId);
    }

    private static string Md5Uuid(string input)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes(input));
        var hex = Convert.ToHexStringLower(bytes);
        return $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..]}";
    }
}
