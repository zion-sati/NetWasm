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

    // The method itself stays with its link, and the name alone decides whether two links are the same.
    [Fact]
    public void ALinkKeepsItsMethodAndComparesByItsName()
    {
        var method = Method("Callee");
        var chain = InlineChain.Of(method, null);

        Assert.Same(method, chain.Copied);
        Assert.Equal(method.CanonicalName, chain.Method);
        Assert.Same(method, InlineChain.Behind(chain, new InlineChain("Outer", null)).Copied);
        Assert.Equal(new InlineChain(method.CanonicalName, null), chain);
        Assert.Equal(new InlineChain(method.CanonicalName, null).GetHashCode(), chain.GetHashCode());
        Assert.NotEqual(chain, InlineChain.Of(Method("Other"), null));
        Assert.False(chain.Equals(null));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => InlineChain.Of(null!, null));
        Assert.Throws<ArgumentNullException>(() => new InlineChain(null!, null));
        Assert.Throws<ArgumentNullException>(() => InlineChain.Behind(null, null!));
    }

    private static MethodInstanceModel Method(string name)
    {
        var assembly = new AssemblyIdentity("fixture");
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        return new(new(new(assembly, 0x06000001), new(assembly, 0x02000001), name, true, signature, 1),
            CliTypeIdentity.Named(assembly, "", name, false), [], signature);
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
