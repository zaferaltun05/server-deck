using System.Reflection;
using System.Text;
using ServerDeck.Core.Metrics;
using ServerDeck.Core.Security;

var builder = WebApplication.CreateBuilder(args);

// Bare-metal default: localhost-only (127.0.0.1:8080). Docker overrides to 0.0.0.0:8080 with -p 127.0.0.1:8080:8080.
string listenUrl = Environment.GetEnvironmentVariable("SERVERDECK_BIND") ?? "http://127.0.0.1:8080";
builder.WebHost.UseUrls(listenUrl);

var app = builder.Build();

string dataDir = Environment.GetEnvironmentVariable("SERVERDECK_DATA_DIR")
    ?? Path.Combine(AppContext.BaseDirectory, "data");
var authStore = new AuthStore(Path.Combine(dataDir, "auth.json"), Environment.GetEnvironmentVariable("SERVERDECK_PASSWORD"));
var sessions = new SessionManager(TimeSpan.FromHours(4));
var collector = new MetricsCollector(120);

// Periodic background sampler + expired session pruner
using var bgTimer = new PeriodicTimer(TimeSpan.FromSeconds(5));
var bgCts = new CancellationTokenSource();
_ = Task.Run(async () =>
{
    while (await bgTimer.WaitForNextTickAsync(bgCts.Token))
    {
        collector.Sample();
        sessions.PruneExpired();
    }
});

string? ExtractBearer(HttpContext ctx)
{
    string? auth = ctx.Request.Headers.Authorization.FirstOrDefault();
    return auth is not null && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth[7..].Trim() : null;
}

bool IsAuthorized(HttpContext ctx) => !authStore.NeedsSetup && sessions.Validate(ExtractBearer(ctx));

string LoadHtml()
{
    var asm = Assembly.GetExecutingAssembly();
    using var s = asm.GetManifestResourceStream("ServerDeck.Server.wwwroot.index.html")!;
    using var r = new StreamReader(s, Encoding.UTF8);
    return r.ReadToEnd();
}

string cachedHtml = LoadHtml();

app.MapGet("/", () => Results.Content(cachedHtml, "text/html; charset=utf-8"));
app.MapGet("/api/auth/status", () => Results.Ok(new { needsSetup = authStore.NeedsSetup }));

app.MapPost("/api/auth/setup", (LoginRequest req) =>
{
    if (!authStore.NeedsSetup) return Results.Conflict(new { error = "Already configured." });
    if (!authStore.CompleteFirstTimeSetup(req.Password, out var err))
        return Results.BadRequest(new { error = err });
    return Results.Ok(new { token = sessions.CreateSession() });
});

app.MapPost("/api/auth/login", (LoginRequest req) =>
{
    if (authStore.NeedsSetup) return Results.Conflict(new { error = "Initial setup required." });
    if (!authStore.VerifyLogin(req.Password)) return Results.Unauthorized();
    return Results.Ok(new { token = sessions.CreateSession() });
});

app.MapPost("/api/auth/logout", (HttpContext ctx) =>
{
    sessions.Revoke(ExtractBearer(ctx));
    return Results.Ok(new { ok = true });
});

app.MapGet("/api/metrics/live", (HttpContext ctx) =>
{
    if (!IsAuthorized(ctx)) return Results.Unauthorized();
    return Results.Ok(collector.Sample());
});

app.MapGet("/api/metrics/history", (HttpContext ctx) =>
{
    if (!IsAuthorized(ctx)) return Results.Unauthorized();
    return Results.Ok(collector.GetHistory());
});

Console.WriteLine($"ServerDeck v1.2.1 listening on {listenUrl} (First-time setup: {authStore.NeedsSetup})");
app.Run();
bgCts.Cancel();

internal sealed record LoginRequest(string Password);
