// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class EarlyCutoffVerifierTests
{
    private static readonly byte[] Module = [1, 2, 3];

    // Nothing to prove without verification, without a cutoff, or where the cutoff patched nothing.
    [Theory]
    [InlineData("unverified")]
    [InlineData("no cutoff")]
    [InlineData("declined")]
    [InlineData("same")]
    public void ACompileWhoseCutoffPatchedTheSameModuleOrNonePasses(string cutoff) => new EarlyCutoffVerifier().Verify(
        EmissionFixtures.Options with { VerifyCompiledUnits = cutoff != "unverified" },
        cutoff switch
        {
            "unverified" => new([9], 1, "patched"),
            "no cutoff" => null,
            "declined" => new(null, 0, "declined"),
            _ => new([1, 2, 3], 1, "patched"),
        }, Module);

    [Fact]
    public void AnotherModuleFailsNamingWhereItDiffers()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => new EarlyCutoffVerifier().Verify(
            EmissionFixtures.Options with { VerifyCompiledUnits = true }, new([1, 2, 4], 1, "patched 1\n"), Module));

        Assert.Equal("The early cutoff patched a module that differs from the full compile's at byte 2 (patched 1).", failure.Message);
    }
}
