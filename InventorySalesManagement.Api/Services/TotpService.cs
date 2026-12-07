using System.Security.Cryptography;
using System.Text;
using QRCoder;

namespace InventorySalesManagement.Api.Services;

public interface ITotpService
{
    string GenerateSecret();
    string BuildOtpAuthUri(string userName, string secret, string issuer = "InventorySalesManagement");
    string GenerateQrCodeDataUri(string otpAuthUri);
    string ComputeCode(string base32Secret, long timeStep);
    bool VerifyCode(string base32Secret, string code, long? lastUsedStep, out long matchedStep);
    long GetCurrentTimeStep(DateTimeOffset? now = null);
}

/// <summary>
/// RFC 6238 TOTP implementation (HMAC-SHA1, 6 digits, 30-second step) with Base32 secret generation and replay protection.
/// </summary>
public class TotpService : ITotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;
    private const int Digits = 6;
    private const int AllowedClockDriftSteps = 1;

    public string GenerateSecret()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(20);
        return EncodeBase32(bytes);
    }

    public string BuildOtpAuthUri(string userName, string secret, string issuer = "InventorySalesManagement")
    {
        string safeIssuer = Uri.EscapeDataString(issuer);
        string safeAccount = Uri.EscapeDataString(userName.Trim());
        return $"otpauth://totp/{safeIssuer}:{safeAccount}?secret={secret}&issuer={safeIssuer}&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
    }

    public string GenerateQrCodeDataUri(string otpAuthUri)
    {
        using var generator = new QRCodeGenerator();
        using QRCodeData data = generator.CreateQrCode(otpAuthUri, QRCodeGenerator.ECCLevel.Q);
        var svgQr = new SvgQRCode(data);
        string svg = svgQr.GetGraphic(5);
        string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
        return $"data:image/svg+xml;base64,{base64}";
    }

    public long GetCurrentTimeStep(DateTimeOffset? now = null)
    {
        long unixSeconds = (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        return unixSeconds / StepSeconds;
    }

    public string ComputeCode(string base32Secret, long timeStep)
    {
        byte[] key = DecodeBase32(base32Secret);
        byte[] counter = BitConverter.GetBytes(timeStep);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(counter);
        }

        byte[] hash = HMACSHA1.HashData(key, counter);
        int offset = hash[^1] & 0x0F;
        int binary =
            ((hash[offset] & 0x7F) << 24) |
            ((hash[offset + 1] & 0xFF) << 16) |
            ((hash[offset + 2] & 0xFF) << 8) |
            (hash[offset + 3] & 0xFF);

        int otp = binary % 1_000_000;
        return otp.ToString("D6");
    }

    public bool VerifyCode(string base32Secret, string code, long? lastUsedStep, out long matchedStep)
    {
        matchedStep = 0;
        if (string.IsNullOrWhiteSpace(base32Secret) || string.IsNullOrWhiteSpace(code))
            return false;

        string normalized = code.Trim().Replace(" ", "", StringComparison.Ordinal);
        if (normalized.Length != Digits || !normalized.All(char.IsAsciiDigit))
            return false;

        long currentStep = GetCurrentTimeStep();
        byte[] providedBytes = Encoding.ASCII.GetBytes(normalized);

        for (long offset = -AllowedClockDriftSteps; offset <= AllowedClockDriftSteps; offset++)
        {
            long candidateStep = currentStep + offset;
            if (candidateStep < 0) continue;

            string expected = ComputeCode(base32Secret, candidateStep);
            byte[] expectedBytes = Encoding.ASCII.GetBytes(expected);
            if (CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
            {
                if (lastUsedStep.HasValue && candidateStep <= lastUsedStep.Value)
                {
                    return false;
                }

                matchedStep = candidateStep;
                return true;
            }
        }

        return false;
    }

    private static string EncodeBase32(byte[] data)
    {
        var result = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (byte b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                result.Append(Base32Alphabet[(buffer >> (bitsLeft - 5)) & 0x1F]);
                bitsLeft -= 5;
            }
        }

        if (bitsLeft > 0)
        {
            result.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);
        }

        return result.ToString();
    }

    private static byte[] DecodeBase32(string base32)
    {
        string cleaned = base32.Trim().Replace("=", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
        var bytes = new List<byte>(cleaned.Length * 5 / 8);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (char c in cleaned)
        {
            int val = Base32Alphabet.IndexOf(c);
            if (val < 0)
                throw new FormatException("Invalid Base32 character in TOTP secret.");

            buffer = (buffer << 5) | val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bytes.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }

        return bytes.ToArray();
    }
}
