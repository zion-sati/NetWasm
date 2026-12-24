// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

public sealed class InlineChainTests
{
    // An instruction of the callee's own body takes the outer chain as it is.
    [Fact]
    public void AnInstructionThatBroughtNoChainTakesTheOuterOne()
    {
        var outer = new InlineChain("Callee", new InlineChain("Caller's callee", null));

        Assert.Same(outer, InlineChain.Behind(null, outer));
    }

    // One the callee's body had inlined keeps its own methods innermost, then the callee and the call's chain.
    [Fact]
    public void AnInstructionThatBroughtAChainKeepsItInnermost()
    {
        var outer = new InlineChain("Callee", new InlineChain("Outer", null));
        var brought = new InlineChain("Inner", new InlineChain("Middle", null));

        var chain = InlineChain.Behind(brought, outer);

        Assert.Equal(["Inner", "Middle", "Callee", "Outer"], Methods(chain));
        Assert.Same(outer, chain.Outer!.Outer);
        Assert.Equal(["Inner", "Middle"], Methods(brought));
    }

    [Fact]
    public void ContainsFindsAMethodAnywhereOnTheChain()
    {
        var chain = new InlineChain("Inner", new InlineChain("Middle", new InlineChain("Outer", null)));

        Assert.True(InlineChain.Contains(chain, "Inner"));
        Assert.True(InlineChain.Contains(chain, "Outer"));
        Assert.False(InlineChain.Contains(chain, "Other"));
        Assert.False(InlineChain.Contains(chain, "outer"));
        Assert.False(InlineChain.Contains(null, "Inner"));
    }

    // Two chains of the same methods are the same chain, so instructions that carry them compare equal.
    [Fact]
    public void ChainsCompareByTheirMethods()
    {
        Assert.Equal(new InlineChain("A", new InlineChain("B", null)), new InlineChain("A", new InlineChain("B", null)));
        Assert.NotEqual(new InlineChain("A", new InlineChain("B", null)), new InlineChain("A", new InlineChain("C", null)));
        Assert.NotEqual(
            new CilInstruction(0, 1, CilOperation.Call, new CilOperand.None()) { InlinedFrom = new InlineChain("A", null) },
            new CilInstruction(0, 1, CilOperation.Call, new CilOperand.None()));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new InlineChain(null!, null));
        Assert.Throws<ArgumentNullException>(() => InlineChain.Behind(null, null!));
        Assert.Throws<ArgumentNullException>(() => InlineChain.Contains(null, null!));
    }

    private static List<string> Methods(InlineChain? chain)
    {
        var methods = new List<string>();
        for (var link = chain; link is not null; link = link.Outer)
        {
            methods.Add(link.Method);
        }
        return methods;
    }
}
