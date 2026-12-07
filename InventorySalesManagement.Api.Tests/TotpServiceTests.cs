using InventorySalesManagement.Api.Services;

namespace InventorySalesManagement.Api.Tests;

public class TotpServiceTests
{
    private readonly TotpService _totp = new();

    [Fact]
    public void GenerateSecret_ReturnsValidBase32AndBuildsOtpAuthUri()
    {
        string secret = _totp.GenerateSecret();
        Assert.False(string.IsNullOrWhiteSpace(secret));
        Assert.True(secret.Length >= 32);

        string uri = _totp.BuildOtpAuthUri("sales", secret);
        Assert.StartsWith("otpauth://totp/InventorySalesManagement:sales", uri);
        Assert.Contains($"secret={secret}", uri);
        Assert.Contains("issuer=InventorySalesManagement", uri);

        string qr = _totp.GenerateQrCodeDataUri(uri);
        Assert.StartsWith("data:image/svg+xml;base64,", qr);
    }

    [Fact]
    public void VerifyCode_AcceptsCurrentStepAndRejectsReplay()
    {
        string secret = _totp.GenerateSecret();
        long currentStep = _totp.GetCurrentTimeStep();
        string code = _totp.ComputeCode(secret, currentStep);

        Assert.True(_totp.VerifyCode(secret, code, lastUsedStep: null, out long matchedStep));
        Assert.Equal(currentStep, matchedStep);

        // Reusing the same 6-digit code in the same 30s step must be rejected.
        Assert.False(_totp.VerifyCode(secret, code, lastUsedStep: matchedStep, out _));
    }

    [Fact]
    public void VerifyCode_RejectsInvalidOrMalformedCodes()
    {
        string secret = _totp.GenerateSecret();
        Assert.False(_totp.VerifyCode(secret, "abcdef", null, out _));
        Assert.False(_totp.VerifyCode(secret, "123", null, out _));
        Assert.False(_totp.VerifyCode(secret, "", null, out _));
    }
}
