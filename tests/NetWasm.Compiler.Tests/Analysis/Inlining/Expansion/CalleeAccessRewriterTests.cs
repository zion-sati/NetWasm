// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class CalleeAccessRewriterTests
{
    private static readonly CalleeLocals Locals = new(10, 20);
    private static readonly CilInstruction Receiver = I(1, CilOperation.LoadLocalAddress, Local(3));
    private static readonly ManagedInliningPlan Callee = Plan(Instance("Callee", false, Integer, Integer), Body([], [I(0, CilOperation.Return)]));
    private readonly CalleeAccessRewriter _rewriter = new();

    [Theory]
    [InlineData("LoadArgument", 1, "LoadLocal", 11)]
    [InlineData("LoadArgumentAddress", 1, "LoadLocalAddress", 11)]
    [InlineData("StoreArgument", 1, "StoreLocal", 11)]
    [InlineData("LoadLocal", 1, "LoadLocal", 21)]
    [InlineData("LoadLocalAddress", 1, "LoadLocalAddress", 21)]
    [InlineData("StoreLocal", 1, "StoreLocal", 21)]
    [InlineData("LoadArgument", 0, "LoadLocalAddress", 3)]
    [InlineData("LoadArgument", 2, "LoadArgument", 4)]
    [InlineData("LoadArgumentAddress", 2, "LoadArgumentAddress", 4)]
    public void AnAccessNamesTheCallersSlot(string operation, int index, string rewritten, int slot) => Assert.Equal(
        ExpansionShapes.Made(Enum.Parse<CilOperation>(rewritten), Local(slot)),
        _rewriter.Rewrite(
            I(5, Enum.Parse<CilOperation>(operation), Local(index)),
            ExpansionShapes.Inlined(Callee, Receiver, forwarded: (2, I(2, CilOperation.LoadArgument, Local(4)))), Locals));

    // A forwarded local's address is the local's; an unbound receiver is an argument like any other.
    [Fact]
    public void AForwardedLocalsFieldsAreReadInPlace()
    {
        var call = ExpansionShapes.Inlined(Callee, forwarded: (2, I(2, CilOperation.LoadLocal, Local(4))));

        Assert.Equal(ExpansionShapes.Made(CilOperation.LoadLocalAddress, Local(4)),
            _rewriter.Rewrite(I(5, CilOperation.LoadArgumentAddress, Local(2)), call, Locals));
        Assert.Equal(ExpansionShapes.Made(CilOperation.LoadLocal, Local(10)),
            _rewriter.Rewrite(I(5, CilOperation.LoadArgument, Local(0)), call, Locals));
    }

    [Fact]
    public void AnyOtherInstructionOnlyTakesTheCallsSourceOffset() => Assert.Equal(
        ExpansionShapes.Made(CilOperation.Add), _rewriter.Rewrite(I(5, CilOperation.Add), ExpansionShapes.Inlined(Callee), Locals));

    // A call copied with its loop or its path reports the line it was at, and so does what is inlined in its place: never the
    // callee's own.
    [Theory]
    [InlineData(null, 70)]
    [InlineData(90, 90)]
    public void WhatIsInlinedReportsTheCallsLine(int? site, int line)
    {
        var call = ExpansionShapes.Inlined(Callee, site: ExpansionShapes.Site with { SequencePointOffset = site });

        Assert.Equal(line, _rewriter.Rewrite(I(5, CilOperation.Add) with { SequencePointOffset = 3 }, call, Locals).LineOffset);
        Assert.Equal(line, call.Synthesize(CilOperation.Pop, new CilOperand.None()).LineOffset);
    }

    [Theory]
    [InlineData("LoadArgument")]
    [InlineData("LoadArgumentAddress")]
    [InlineData("LoadLocal")]
    public void AnAccessWithoutAnIndexFails(string operation) => Assert.Equal(
        "Inline argument and local operations require index operands.",
        Assert.Throws<InvalidOperationException>(() => _rewriter.Rewrite(
            I(5, Enum.Parse<CilOperation>(operation)), ExpansionShapes.Inlined(Callee, Receiver), Locals)).Message);

    [Fact]
    public void ItNeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => _rewriter.Rewrite(null!, ExpansionShapes.Inlined(Callee), Locals));
        Assert.Throws<ArgumentNullException>(() => _rewriter.Rewrite(I(5, CilOperation.Add), null!, Locals));
    }
}
