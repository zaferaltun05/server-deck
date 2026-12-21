using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ServerDeck.Core.Security;

public static class PasswordHasher
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public static string Hash(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 10)
            throw new ArgumentException("Password must be at least 10 characters.", nameof(password));

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"pbkdf2-sha256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string encodedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(encodedHash)) return false;
        var parts = encodedHash.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2-sha256") return false;
        if (!int.TryParse(parts[1], out int iter) || iter < 10_000) return false;

        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expected = Convert.FromBase64String(parts[3]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iter, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch { return false; }
    }

    public static string GenerateToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
}

public sealed class AuthStore
{
    private readonly string _filePath;
    private readonly object _gate = new();
    private string? _passwordHash;

    public bool NeedsSetup { get { lock (_gate) return string.IsNullOrEmpty(_passwordHash); } }

    public AuthStore(string filePath, string? envPassword = null)
    {
        _filePath = filePath;
        if (!string.IsNullOrWhiteSpace(envPassword))
        {
            _passwordHash = PasswordHasher.Hash(envPassword);
            return;
        }
        if (File.Exists(filePath))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(filePath, Encoding.UTF8));
                if (doc.RootElement.TryGetProperty("passwordHash", out var h))
                    _passwordHash = h.GetString();
            }
            catch { }
        }
    }

    public bool CompleteFirstTimeSetup(string password, out string? error)
    {
        lock (_gate)
        {
            if (!string.IsNullOrEmpty(_passwordHash))
            {
                error = "Initial setup has already been completed.";
                return false;
            }
            try
            {
                string hash = PasswordHasher.Hash(password);
                var dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_filePath, JsonSerializer.Serialize(new { passwordHash = hash, createdUtc = DateTimeOffset.UtcNow }), Encoding.UTF8);
                _passwordHash = hash;
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }

    public bool VerifyLogin(string password)
    {
        lock (_gate)
        {
            if (string.IsNullOrEmpty(_passwordHash)) return false;
            return PasswordHasher.Verify(password, _passwordHash);
        }
    }
}

public sealed class SessionManager
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _sessions = new();
    private readonly TimeSpan _ttl;
    private readonly int _maxSessions;

    public SessionManager(TimeSpan? ttl = null, int maxSessions = 64)
    {
        _ttl = ttl ?? TimeSpan.FromHours(4);
        _maxSessions = Math.Max(4, maxSessions);
    }

    public string CreateSession(DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        PruneExpired(now);
        if (_sessions.Count >= _maxSessions)
        {
            foreach (var oldest in _sessions.OrderBy(kv => kv.Value).Take(_sessions.Count - _maxSessions + 1))
                _sessions.TryRemove(oldest.Key, out _);
        }
        string token = PasswordHasher.GenerateToken();
        _sessions[token] = now + _ttl;
        return token;
    }

    public bool Validate(string? token, DateTimeOffset? nowUtc = null)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        if (!_sessions.TryGetValue(token, out var expires)) return false;
        if (expires <= now)
        {
            _sessions.TryRemove(token, out _);
            return false;
        }
        return true;
    }

    public bool Revoke(string? token) => !string.IsNullOrWhiteSpace(token) && _sessions.TryRemove(token, out _);

    public int PruneExpired(DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        int removed = 0;
        foreach (var kv in _sessions)
        {
            if (kv.Value <= now && _sessions.TryRemove(kv.Key, out _))
                removed++;
        }
        return removed;
    }

    public int ActiveCount => _sessions.Count;
}
