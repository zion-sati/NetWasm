// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

// Under verification each restored body is emitted too, and any difference from emission fails the compile, naming what
// differs.
public sealed class RestoredBodyVerifierTests
{
    private readonly RestoredBodyVerifier _verifier = new();

    [Fact]
    public void ARestoredUnitThatMatchesEmissionIsAccepted() =>
        _verifier.Verify("Program::Run", BatchFixtures.Emission([0x00, 0x0B]), BatchFixtures.Emission([0x00, 0x0B]));

    [Theory]
    [InlineData("name")]
    [InlineData("type")]
    [InlineData("type", "result")]
    [InlineData("body")]
    [InlineData("inlining")]
    [InlineData("inlining", "aggressive")]
    [InlineData("call sites")]
    [InlineData("environment key")]
    [InlineData("instruction count")]
    [InlineData("block counts")]
    public void ARestoredUnitThatDiffersFromEmissionFailsTheCompile(string difference, string? variant = null)
    {
        byte[] body = [0x00, 0x01, 0x0B];
        var emitted = BatchFixtures.Emission(body);
        var restored = (difference, variant) switch
        {
            ("name", _) => BatchFixtures.Emission(body, function => function with { Name = "Other" }),
            ("type", null) => BatchFixtures.Emission(body, function => function with { Type = WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4) }),
            ("type", _) => BatchFixtures.Emission(body, function => function with { Type = WasmFunctionType.Create(CliValueKind.I8) }),
            ("body", _) => BatchFixtures.Emission([0x00, 0x00, 0x0B]),
            ("inlining", null) => BatchFixtures.Emission(body, function => function with { IsNoInlining = true }),
            ("inlining", _) => BatchFixtures.Emission(body, function => function with { IsAggressiveInlining = true }),
            ("call sites", _) => BatchFixtures.Emission(body, function => function with { CallSites = [5] }),
            ("environment key", _) => BatchFixtures.Emission(body, environment: "env"),
            ("instruction count", _) => BatchFixtures.Emission(body, instructions: 4),
            _ => BatchFixtures.Emission(body, blocks: 2),
        };

        var failure = Assert.Throws<InvalidOperationException>(() => _verifier.Verify("Program::Run", restored, emitted));

        Assert.Equal($"The compiled unit of Program::Run restored a {difference} that differs from emission" +
            (difference == "body" ? " at byte 1: restored 00000B, emitted 00010B." : "."), failure.Message);
    }

    // The excerpt is the 24 bytes from 8 before the difference.
    [Fact]
    public void ALongBodysDifferenceIsShownWithTheBytesAroundIt()
    {
        var body = Enumerable.Range(0, 64).Select(static value => (byte)value).ToArray();
        var changed = body.ToArray();
        changed[20] = 0xFF;

        var failure = Assert.Throws<InvalidOperationException>(() => _verifier.Verify("Program::Run",
            BatchFixtures.Emission(changed), BatchFixtures.Emission(body)));

        Assert.EndsWith($"at byte 20: restored {Convert.ToHexString(changed.AsSpan(12, 24))}, " +
            $"emitted {Convert.ToHexString(body.AsSpan(12, 24))}.", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BothBodiesAreRequired()
    {
        Assert.Throws<ArgumentNullException>("restored", () => _verifier.Verify("", null!, null!));
        Assert.Throws<ArgumentNullException>("emitted", () => _verifier.Verify("", BatchFixtures.Emission([]), null!));
    }
}
