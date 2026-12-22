// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class CallHoistingStateTests
{
    [Fact]
    public void HoldsTheBodyAndWhatItsInstructionsNeed()
    {
        var body = Body([Arg(0), Call(Sqrt)]);
        var landed = new int[3];
        HashSet<(bool, int)> exposed = [(false, 1)];

        var state = new CallHoistingState(body, landed, exposed);

        Assert.Same(body, state.Body);
        Assert.Equal(body.Instructions, state.Instructions);
        Assert.Same(landed, state.Landed);
        Assert.Equal(2, state.Kinds.Length);
        Assert.Same(exposed, state.Exposed);
        Assert.Equal(body.Locals, state.Locals.ToImmutable());
        Assert.Equal(body.LocalSignatureTypes, state.LocalTypes.ToImmutable());
        Assert.Empty(state.Claimed);
        Assert.Empty(state.Hoisted);
        Assert.False(state.HasReplacements);
    }

    [Fact]
    public void ReplacementsStartAsEachInstructionAloneAndAreMadeOnce()
    {
        var state = State([Arg(0), Call(Sqrt)]);

        var replacements = state.Replacements;

        Assert.Equal([[state.Instructions[0]], [state.Instructions[1]]], replacements.Select(static list => list.ToArray()));
        Assert.Same(replacements, state.Replacements);
        Assert.True(state.HasReplacements);
    }

    [Fact]
    public void RejectsAMissingBodyLandingsOrExposedSlots()
    {
        Assert.Throws<ArgumentNullException>(() => new CallHoistingState(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => new CallHoistingState(Body([Arg(0)]), null!, []));
        Assert.Throws<ArgumentNullException>(() => new CallHoistingState(Body([Arg(0)]), [], null!));
    }
}
