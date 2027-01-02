// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class ComparedTypeUseFinderTests
{
    private static readonly MethodInstanceModel Owner = Method("Owner", 10, 1, returns: false);
    private static readonly CilMethodBody Compared = Body(Owner, [.. Compares(Circle), Row(CilOperation.Return, 0)]);

    // The argument passed to the call that reads its class is a comparison; a use of another kind there stays, as does one
    // passed on to a call nothing compares.
    [Fact]
    public void OnlyAnArgumentPassedToAComparedReadIsAComparison()
    {
        var passed = new KnownArgumentUse(KnownArgumentUseKind.PassedOn, 0, 1, CalleeArgument: 0, Callee: ClassOf);
        var receiver = new KnownArgumentUse(KnownArgumentUseKind.Receiver, 0, 1, Callee: ClassOf);
        var elsewhere = new KnownArgumentUse(KnownArgumentUseKind.PassedOn, 0, 2, CalleeArgument: 0, Callee: ClassOf);

        Assert.Equal([new(KnownArgumentUseKind.TypeComparison, 0, 1, Tested: Circle), receiver, elsewhere],
            Find(new Finds([passed, receiver, elsewhere])));
    }

    // A body whose uses cannot all be named has none to rename.
    [Fact]
    public void NoAnswerStaysNone()
    {
        Assert.True(Find(new Finds(default)).IsDefault);
        Assert.Empty(Find(new Finds([])));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var (validated, origins) = Analyze(Compared);

        Assert.Throws<ArgumentNullException>(() => new ComparedTypeUseFinder(null!, new ComparedTypes()));
        Assert.Throws<ArgumentNullException>(() => new ComparedTypeUseFinder(new Finds([]), null!));
        Assert.Throws<ArgumentNullException>(() =>
            new ComparedTypeUseFinder(new Finds([]), new ComparedTypes()).Find(null!, validated, origins, 0));
    }

    private static ImmutableArray<KnownArgumentUse> Find(Finds uses)
    {
        var (validated, origins) = Analyze(Compared);
        return new ComparedTypeUseFinder(uses, new ComparedTypes()).Find(Compared, validated, origins, 0);
    }

    private sealed class Finds(ImmutableArray<KnownArgumentUse> uses) : IKnownArgumentUseFinder
    {
        public ImmutableArray<KnownArgumentUse> Find(
            CilMethodBody body, ValidatedControlFlowGraph validated, StackSlotOrigins origins, int argument) => uses;
    }
}
