// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptProgramVerifierTests
{
    private readonly ReachableProgram _program = Kept((Edited, ["text"])) with
    {
        MethodContributions = new Dictionary<string, MethodContribution>
        {
            ["one"] = new(Edited.Definition.Key, new(1, 1)) { FlowSites = [new(1, "callee")] },
            ["two"] = new(Other.Definition.Key, new(2, 2)),
        },
    };

    [Fact]
    public void EqualProgramsPass() => Verify(_program with
    {
        MethodContributions = _program.MethodContributions.Reverse().ToDictionary(StringComparer.Ordinal),
    });

    [Fact]
    public void AnotherPartFails() => Assert.Contains("differs from the analyzed one in what ",
        Assert.Throws<InvalidOperationException>(() => Verify(_program with { StringLiterals = ["text", "more"] })).Message, StringComparison.Ordinal);

    [Fact]
    public void AnotherContributionFails() => Assert.EndsWith("in what its methods add.", Assert.Throws<InvalidOperationException>(() => Verify(_program with
    {
        MethodContributions = new Dictionary<string, MethodContribution>(_program.MethodContributions) { ["one"] = new(Edited.Definition.Key, new(1, 1)) },
    })).Message, StringComparison.Ordinal);

    private void Verify(ReachableProgram whole) => new KeptProgramVerifier(new KeptProgramPartWriterFactory()).Verify(_program, whole, NoRuntimeIntrinsics.Instance);
}
