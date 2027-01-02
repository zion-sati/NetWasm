// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

#pragma warning disable CA1859 // The tests dispatch through the counter's interface.
public sealed class InlineChainCopyCounterTests
{
    private static readonly IInlinedCopyCounter Counter = new InlineChainCopyCounter(new Grown());
    private static readonly MethodInstanceModel Compiled = Method("Compiled");
    private static readonly MethodInstanceModel Callee = Method("Callee");

    [Fact]
    public void TheMethodBeingCompiledIsACopyOfItself()
    {
        Assert.Equal(new(1, 1), Counter.Count(Compiled, Call(null), Compiled));
        Assert.Equal(new(2, 2), Counter.Count(Compiled, Call(Chain(Compiled)), Compiled));
        Assert.Equal(new(1, 2), Counter.Count(Compiled, Call(Chain(Method("Between"))), Compiled));
    }

    // A call copied out of the callee's own body, however many inlines ago, stands in that copy. The bodies are counted out
    // to the outermost copy, and no further.
    [Fact]
    public void EachInliningOfTheCalleeOnTheChainIsACopy()
    {
        Assert.Equal(new(1, 1), Counter.Count(Compiled, Call(Chain(Callee)), Callee));
        Assert.Equal(new(2, 2), Counter.Count(Compiled, Call(Chain(Callee, Callee, Method("Outer"))), Callee));
        Assert.Equal(new(1, 2), Counter.Count(Compiled, Call(Chain(Method("Inner"), Callee, Method("Outer"))), Callee));
        Assert.Equal(new(2, 3), Counter.Count(Compiled, Call(Chain(Callee, Method("Between"), Callee)), Callee));
    }

    // Only the call's own chain counts: the callee inlined beside it, at another call, is no copy around it.
    [Fact]
    public void ACallOfAMethodOffItsChainStandsInNone()
    {
        Assert.Equal(default, Counter.Count(Compiled, Call(null), Callee));
        Assert.Equal(default, Counter.Count(Compiled, Call(Chain(Method("Sibling"), Method("Outer"))), Callee));
    }

    // A cycle through another method is no call of itself.
    [Fact]
    public void AMethodCallsItselfWhereEveryBodyIsItsOwn()
    {
        Assert.True(new InlinedCopies(2, 2).CallsItself);
        Assert.False(new InlinedCopies(1, 2).CallsItself);
    }

    // As .NET's JIT, the exact instantiation recurses; another instantiation of the same method does not.
    [Fact]
    public void AnotherInstantiationOfTheMethodDoesNotRecurse()
    {
        var first = Method("Generic", Method("A").DeclaringType);
        var second = Method("Generic", Method("B").DeclaringType);

        Assert.Equal(default, Counter.Count(first, Call(null), second));
        Assert.Equal(default, Counter.Count(Compiled, Call(Chain(first)), second));
        Assert.Equal(new(1, 1), Counter.Count(Compiled, Call(Chain(first)), Method("Generic", Method("A").DeclaringType)));
    }

    // One the detector finds grown from a copy, on the chain or being compiled, is that copy once more. A link that has
    // only its method's name is none.
    [Fact]
    public void AnInstantiationGrownFromACopyIsACopy()
    {
        var first = Method("Generic", Method("A").DeclaringType);
        var grown = Method("Generic", Method("Grown").DeclaringType);

        Assert.Equal(new(1, 1), Counter.Count(first, Call(null), grown));
        Assert.Equal(new(1, 1), Counter.Count(Compiled, Call(InlineChain.Of(first, null)), grown));
        Assert.Equal(new(1, 2), Counter.Count(Compiled, Call(InlineChain.Of(Callee, InlineChain.Of(first, null))), grown));
        Assert.Equal(default, Counter.Count(Compiled, Call(Chain(first)), grown));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new InlineChainCopyCounter(null!));
        Assert.Throws<ArgumentNullException>(() => Counter.Count(null!, Call(null), Callee));
        Assert.Throws<ArgumentNullException>(() => Counter.Count(Compiled, null!, Callee));
        Assert.Throws<ArgumentNullException>(() => Counter.Count(Compiled, Call(null), null!));
    }

    private static MethodInstanceModel Method(string type, params CliTypeIdentity[] arguments) => new(
        ValidationTestData.Method(),
        CliTypeIdentity.Named(ValidationTestData.Assembly, "", type, false),
        [.. arguments],
        ValidationTestData.Method().Signature);

    private static InlineChain Chain(params MethodInstanceModel[] methods)
    {
        InlineChain? chain = null;
        for (var index = methods.Length - 1; index >= 0; index--)
        {
            chain = new InlineChain(methods[index].CanonicalName, chain);
        }
        return chain!;
    }

    private static CilInstruction Call(InlineChain? chain) =>
        new(0, 1, CilOperation.Call, new CilOperand.None()) { InlinedFrom = chain };

    // Generic<Grown> grows from Generic<A>.
    private sealed class Grown : IGrownCopyDetector
    {
        public bool Detect(MethodInstanceModel callee, MethodInstanceModel copy, InlineChain? inner) =>
            callee.MethodArguments is [{ FullName: "Grown" }] && copy.MethodArguments is [{ FullName: "A" }];
    }
}
#pragma warning restore CA1859
