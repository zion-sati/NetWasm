// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class ComparedCodeRecordingTests
{
    private static readonly InputFingerprint Own = new(1, 1);

    // The last build's bodies are the program's.
    [Fact]
    public void TheProgramKeepsWhatTheCodeBehindItsComparisonsAdds()
    {
        var rounds = new TypeSwitchFoldTestSupport.Rounds();
        var ledger = new ComparedCodeLedger(rounds);
        Assert.Empty(ledger.Bodies);
        ManagedMethodBody Body(int token) => EditedMethodFixtures.Analysis(Method(token)).Body;
        TypeSwitchFoldRound[] observed = [new() { Round = 1, Compared = [Body(0x06000001), Body(0x06000002)] }, new() { Round = 2, Compared = [Body(0x06000002), Body(0x06000003)] }];
        var program = ValidationTestData.Program() with { Items = new HashSet<InputFingerprint> { Own } };
        var builder = new ComparedCodeRecordingClosureBuilder(EmissionFixtures.Fake<IReachabilityClosureBuilder>((_, _) =>
        {
            foreach (var round in observed) ledger.Observe(round);
            return program;
        }), ledger, new Code());

        var items = builder.Build(null, []).Items;

        Assert.True(items.SetEquals([Own, new(9, 0x06000002), new(9, 0x06000003)]));
        Assert.Equal(observed, rounds.Seen);
    }

    [Fact]
    public void NeedsItsCollaborators()
    {
        var ledger = new ComparedCodeLedger(new TypeSwitchFoldTestSupport.Rounds());
        var inner = EmissionFixtures.Fake<IReachabilityClosureBuilder>((_, _) => null);

        Assert.Throws<ArgumentNullException>("inner", () => new ComparedCodeLedger(null!));
        Assert.Throws<ArgumentNullException>("inner", () => new ComparedCodeRecordingClosureBuilder(null!, ledger, new Code()));
        Assert.Throws<ArgumentNullException>("compared", () => new ComparedCodeRecordingClosureBuilder(inner, null!, new Code()));
        Assert.Throws<ArgumentNullException>("code", () => new ComparedCodeRecordingClosureBuilder(inner, ledger, null!));
    }

    private sealed class Code : IDecidedCodeAnalyzer
    {
        public ReachableMethodAnalysis Analyze(MethodInstanceModel method, CilMethodBody body) =>
            EditedMethodFixtures.Analysis(method) with { Items = [new(9, (ulong)method.Definition.Key.MetadataToken)] };
    }
}
