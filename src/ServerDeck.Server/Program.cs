using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using ServerDeck.Core.Metrics;
using ServerDeck.Core.Security;

var builder = WebApplication.CreateBuilder(args);

// Security default: listen ONLY on localhost (127.0.0.1:8080) unless explicitly configured
string listenUrl = Environment.GetEnvironmentVariable("SERVERDECK_BIND") ?? "http://127.0.0.1:8080";
builder.WebHost.UseUrls(listenUrl);

var app = builder.Build();

string adminPassword = Environment.GetEnvironmentVariable("SERVERDECK_PASSWORD") ?? "ServerDeck!2026";
string passwordHash = PasswordHasher.Hash(adminPassword);
var sessions = new ConcurrentDictionary<string, DateTimeOffset>();
var collector = new MetricsCollector(120);
collector.Sample();

bool IsAuthorized(HttpContext ctx)
{
    string? auth = ctx.Request.Headers.Authorization.FirstOrDefault();
    if (auth is null || !auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return false;
    string token = auth[7..].Trim();
    return sessions.TryGetValue(token, out var exp) && exp > DateTimeOffset.UtcNow;
}

string LoadHtml()
{
    var asm = Assembly.GetExecutingAssembly();
    using var s = asm.GetManifestResourceStream("ServerDeck.Server.wwwroot.index.html")!;
    using var r = new StreamReader(s, Encoding.UTF8);
    return r.ReadToEnd();
}

string cachedHtml = LoadHtml();

app.MapGet("/", () => Results.Content(cachedHtml, "text/html; charset=utf-8"));

app.MapPost("/api/auth/login", (LoginRequest req) =>
{
    if (!PasswordHasher.Verify(req.Password, passwordHash))
        return Results.Unauthorized();
    string token = PasswordHasher.GenerateToken();
    sessions[token] = DateTimeOffset.UtcNow.AddHours(12);
    return Results.Ok(new { token });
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

Console.WriteLine($"ServerDeck v1.0.0 listening on {listenUrl} (Auth required; localhost-only by default)");
app.Run();

internal sealed record LoginRequest(string Password);
