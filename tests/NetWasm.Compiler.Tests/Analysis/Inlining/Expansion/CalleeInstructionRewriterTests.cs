// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class CalleeInstructionRewriterTests
{
    private static readonly ManagedInliningPlan Callee = Plan(Instance("Callee", true), Body([], [I(0, CilOperation.Return)]));
    private readonly CalleeInstructionRewriter _rewriter = new(new Accesses(), new BranchTargetRemapper(new InstructionOffsetResolver()));

    // The access rewrite's result, its branch landed, behind the call's site and the methods the call was inlined through.
    [Fact]
    public void AnInstructionIsTheCallersBehindTheCall()
    {
        var outer = new InlineChain("Outer", null);
        var call = ExpansionShapes.Inlined(Callee) with { Call = ExpansionShapes.Site with { InlinedFrom = outer } };
        var instruction = I(3, CilOperation.Branch, Target(4)) with { CallSite = 9, InlinedFrom = new("Inner", null) };

        var rewritten = _rewriter.Rewrite(instruction, call, new(1, 2), new Dictionary<int, int> { [4] = 40 });

        Assert.Equal(
            instruction with
            {
                NextOffset = 100, // the access rewriter's mark
                Operand = Target(40),
                CallSite = CallSites.Inlined(5, 9),
                InlinedFrom = new("Inner", new(Callee.Method.CanonicalName, outer)),
            },
            rewritten);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => _rewriter.Rewrite(null!, ExpansionShapes.Inlined(Callee), default, new Dictionary<int, int>()));
        Assert.Throws<ArgumentNullException>(() => _rewriter.Rewrite(I(0, CilOperation.Nop), null!, default, new Dictionary<int, int>()));
    }

    private sealed class Accesses : ICalleeAccessRewriter
    {
        public CilInstruction Rewrite(CilInstruction instruction, InlinedCall call, CalleeLocals locals) =>
            instruction with { NextOffset = 100 };
    }
}
