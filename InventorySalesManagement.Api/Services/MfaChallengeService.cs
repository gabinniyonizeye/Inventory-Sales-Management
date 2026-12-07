using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace InventorySalesManagement.Api.Services;

public sealed class MfaChallengePayload
{
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty; // "verify" or "enroll"
    public string Nonce { get; set; } = string.Empty;
    public long ExpiresAtUnix { get; set; }
}

public interface IMfaChallengeService
{
    string CreateChallenge(int userId, string userName, string fullName, string role, bool isEnrollment);
    bool TryValidateChallenge(string token, string expectedPurpose, out MfaChallengePayload? payload);
    void ConsumeChallenge(MfaChallengePayload payload);
}

/// <summary>
/// Issues short-lived, single-use, HMAC-SHA256 signed MFA challenge tokens.
/// Holding a challenge token does NOT grant cookie authentication.
/// </summary>
public class MfaChallengeService : IMfaChallengeService
{
    private static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);
    private readonly byte[] _signingKey;
    private readonly IMemoryCache _cache;

    public MfaChallengeService(IConfiguration configuration, IMemoryCache cache)
    {
        _cache = cache;
        string? configuredKey = configuration["Security:MfaChallengeKey"];
        if (!string.IsNullOrWhiteSpace(configuredKey))
        {
            _signingKey = SHA256.HashData(Encoding.UTF8.GetBytes(configuredKey));
        }
        else
        {
            // Ephemeral per-process CSPRNG key keeps secrets out of source control.
            _signingKey = RandomNumberGenerator.GetBytes(32);
        }
    }

    public string CreateChallenge(int userId, string userName, string fullName, string role, bool isEnrollment)
    {
        var payload = new MfaChallengePayload
        {
            UserId = userId,
            UserName = userName,
            FullName = fullName,
            Role = role,
            Purpose = isEnrollment ? "enroll" : "verify",
            Nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),
            ExpiresAtUnix = DateTimeOffset.UtcNow.Add(ChallengeLifetime).ToUnixTimeSeconds()
        };

        string json = JsonSerializer.Serialize(payload);
        string encodedPayload = Base64UrlEncode(Encoding.UTF8.GetBytes(json));
        byte[] sig = HMACSHA256.HashData(_signingKey, Encoding.ASCII.GetBytes(encodedPayload));
        return $"{encodedPayload}.{Base64UrlEncode(sig)}";
    }

    public bool TryValidateChallenge(string token, string expectedPurpose, out MfaChallengePayload? payload)
    {
        payload = null;
        if (string.IsNullOrWhiteSpace(token)) return false;

        string[] parts = token.Split('.', 2);
        if (parts.Length != 2) return false;

        byte[] expectedSig = HMACSHA256.HashData(_signingKey, Encoding.ASCII.GetBytes(parts[0]));
        byte[] providedSig;
        try
        {
            providedSig = Base64UrlDecode(parts[1]);
        }
        catch
        {
            return false;
        }

        if (!CryptographicOperations.FixedTimeEquals(expectedSig, providedSig))
            return false;

        try
        {
            string json = Encoding.UTF8.GetString(Base64UrlDecode(parts[0]));
            var parsed = JsonSerializer.Deserialize<MfaChallengePayload>(json);
            if (parsed == null) return false;
            if (!string.Equals(parsed.Purpose, expectedPurpose, StringComparison.Ordinal)) return false;
            if (parsed.ExpiresAtUnix < DateTimeOffset.UtcNow.ToUnixTimeSeconds()) return false;
            if (_cache.TryGetValue(GetUsedKey(parsed.Nonce), out _)) return false;

            payload = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void ConsumeChallenge(MfaChallengePayload payload)
    {
        DateTimeOffset expiresAt = DateTimeOffset.FromUnixTimeSeconds(payload.ExpiresAtUnix);
        if (expiresAt <= DateTimeOffset.UtcNow)
            expiresAt = DateTimeOffset.UtcNow.AddMinutes(1);

        _cache.Set(GetUsedKey(payload.Nonce), true, expiresAt);
    }

    private static string GetUsedKey(string nonce) => $"mfa-used:{nonce}";

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        string padded = value.Replace('-', '+').Replace('_', '/');
        int mod = padded.Length % 4;
        if (mod == 2) padded += "==";
        else if (mod == 3) padded += "=";
        return Convert.FromBase64String(padded);
    }
}
