// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class CalleeArgumentUseReaderTests
{
    private static readonly MethodInstanceModel Callee = Method("Callee", 10, 2, returns: false);

    // The callee tests its first argument for null, stores another value to it, and tests that one for IShape.
    [Fact]
    public void OnlyTheValueOnEntryIsRead()
    {
        var bodies = new Bodies(Body(Callee,
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)),
            Argument(1, 0), Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)),
            Argument(0, 0), Tests(Shape, 1), Row(CilOperation.Pop, 1),
            Argument(1, 0), Tests(Circle, 1), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0)));
        var uses = CalleeUses(bodies);

        Assert.Equal([KnownArgumentUseKind.NullTest], uses.Read(Callee, 0).Select(static use => use.Kind));
        Assert.Equal([(KnownArgumentUseKind.TypeTest, Circle)], uses.Read(Callee, 1).Select(static use => (use.Kind, use.Tested!)));
        Assert.Equal(uses.Read(Callee, 0), uses.Read(Callee, 0));
        Assert.Equal(1, bodies.Reads);
    }

    [Fact]
    public void ACalleeThatOnlyThrowsHasNoBodyOrExposesTheArgumentGivesNone()
    {
        var throws = Method("Throws", 11, 1, returns: false);
        var exposes = Method("Exposes", 12, 1, returns: false);
        var uses = CalleeUses(new Bodies(
            Body(throws, Argument(0, 0), Tests(Shape, 1), Row(CilOperation.Throw, 1)),
            Body(exposes, Row(CilOperation.LoadArgumentAddress, 0, new CilOperand.Index(0)), Row(CilOperation.Pop, 1),
                Argument(0, 0), Tests(Shape, 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0))));

        Assert.Empty(uses.Read(throws, 0));
        Assert.Empty(uses.Read(exposes, 0));
        Assert.Empty(uses.Read(Callee, 0));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var finder = new KnownArgumentUseFinder(Resolver.Instance, new BranchOperandCounter(), new LoweredSwitchTestReader(), new TypeTestReader());

        Assert.Throws<ArgumentNullException>(() => new CalleeArgumentUseReader(null!, Analyzer(), finder));
        Assert.Throws<ArgumentNullException>(() => new CalleeArgumentUseReader(new Bodies(), null!, finder));
        Assert.Throws<ArgumentNullException>(() => new CalleeArgumentUseReader(new Bodies(), Analyzer(), null!));
        Assert.Throws<ArgumentNullException>(() => CalleeUses(new Bodies()).Read(null!, 0));
    }
}
