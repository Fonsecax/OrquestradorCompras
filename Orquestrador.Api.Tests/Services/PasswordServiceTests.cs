using System;
using Orquestrador.Api.Services;
using Xunit;

namespace Orquestrador.Api.Tests.Services;

public sealed class PasswordServiceTests
{
    private readonly PasswordService _service = new();

    [Fact]
    public void Hash_ProducesDifferentSaltForSamePassword()
    {
        var first = _service.Hash("SenhaSegura123!");
        var second = _service.Hash("SenhaSegura123!");
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Verify_AcceptsOriginalPasswordAndRejectsOtherPassword()
    {
        var hash = _service.Hash("SenhaSegura123!");
        Assert.True(_service.Verify("SenhaSegura123!", hash));
        Assert.False(_service.Verify("SenhaErrada123!", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("v1.210000.not-base64.not-base64")]
    public void Verify_RejectsMalformedHashes(string value)
    {
        Assert.False(_service.Verify("SenhaSegura123!", value));
    }

    [Fact]
    public void Verify_RejectsUnsafeWorkFactor()
    {
        var parts = _service.Hash("SenhaSegura123!").Split('.');
        parts[1] = "999999999";

        Assert.False(_service.Verify("SenhaSegura123!", string.Join('.', parts)));
    }

    [Fact]
    public void Verify_RejectsUnexpectedKeySize()
    {
        var parts = _service.Hash("SenhaSegura123!").Split('.');
        parts[3] = Convert.ToBase64String(new byte[8]);

        Assert.False(_service.Verify("SenhaSegura123!", string.Join('.', parts)));
    }
}
