// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class FoldedTypeRecordingTests
{
    private static readonly ProgramItemHasher Hasher = new();
    private static readonly InputFingerprint Own = Hasher.Hash(ProgramItemKinds.Types, "Own");

    // A later build finds no comparison where an earlier one's fold was kept (KeptFoldVerifier).
    [Fact]
    public void TheProgramKeepsWhatAnyBuildFolded()
    {
        var rounds = new TypeSwitchFoldTestSupport.Rounds();
        var ledger = new FoldedTypeLedger(rounds);
        TypeSwitchFoldRound[] observed = [new() { Round = 1, FoldedTypes = ["First", "Both"], KeptTypes = ["Kept"] }, new() { Round = 2, FoldedTypes = ["Both"] }];
        var program = ValidationTestData.Program() with { Items = new HashSet<InputFingerprint> { Own } };
        var builder = new FoldedTypeRecordingClosureBuilder(EmissionFixtures.Fake<IReachabilityClosureBuilder>((_, _) =>
        {
            foreach (var round in observed) ledger.Observe(round);
            return program;
        }), ledger, Hasher);

        var items = builder.Build(null, []).Items;

        Assert.True(items.SetEquals([Own, Hasher.Hash(ProgramItemKinds.FoldedTypes, "First"), Hasher.Hash(ProgramItemKinds.FoldedTypes, "Both")]));
        Assert.Equal(observed, rounds.Seen);
    }

    [Fact]
    public void NeedsItsCollaborators()
    {
        var ledger = new FoldedTypeLedger(new TypeSwitchFoldTestSupport.Rounds());
        var inner = EmissionFixtures.Fake<IReachabilityClosureBuilder>((_, _) => null);

        Assert.Throws<ArgumentNullException>("inner", () => new FoldedTypeLedger(null!));
        Assert.Throws<ArgumentNullException>("inner", () => new FoldedTypeRecordingClosureBuilder(null!, ledger, Hasher));
        Assert.Throws<ArgumentNullException>("folded", () => new FoldedTypeRecordingClosureBuilder(inner, null!, Hasher));
        Assert.Throws<ArgumentNullException>("hasher", () => new FoldedTypeRecordingClosureBuilder(inner, ledger, null!));
    }
}
