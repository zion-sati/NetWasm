// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

#pragma warning disable CA1859 // The tests dispatch through the classifier's interface.
public sealed class InlineChainRecursionClassifierTests
{
    private static readonly IRecursiveInlineClassifier Classifier = new InlineChainRecursionClassifier();
    private static readonly MethodInstanceModel Compiled = Method("Compiled");
    private static readonly MethodInstanceModel Callee = Method("Callee");

    [Fact]
    public void ACallOfTheMethodBeingCompiledRecurses() =>
        Assert.True(Classifier.Classify(Compiled, Call(null), Compiled));

    // A call copied out of the callee's own body, however many inlines ago, would inline the callee into itself.
    [Fact]
    public void ACallOfAMethodItWasInlinedThroughRecurses()
    {
        Assert.True(Classifier.Classify(Compiled, Call(Chain(Callee)), Callee));
        Assert.True(Classifier.Classify(Compiled, Call(Chain(Method("Inner"), Callee, Method("Outer"))), Callee));
    }

    // Only the call's own chain counts: the callee inlined beside it, at another call, leaves it inlinable.
    [Fact]
    public void ACallOfAMethodOffItsChainDoesNotRecurse()
    {
        Assert.False(Classifier.Classify(Compiled, Call(null), Callee));
        Assert.False(Classifier.Classify(Compiled, Call(Chain(Method("Sibling"), Method("Outer"))), Callee));
    }

    // As .NET's JIT, the exact instantiation recurses; another instantiation of the same method does not.
    [Fact]
    public void AnotherInstantiationOfTheMethodDoesNotRecurse()
    {
        var first = Method("Generic", Method("A").DeclaringType);
        var second = Method("Generic", Method("B").DeclaringType);

        Assert.False(Classifier.Classify(first, Call(null), second));
        Assert.False(Classifier.Classify(Compiled, Call(Chain(first)), second));
        Assert.True(Classifier.Classify(Compiled, Call(Chain(first)), Method("Generic", Method("A").DeclaringType)));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Classifier.Classify(null!, Call(null), Callee));
        Assert.Throws<ArgumentNullException>(() => Classifier.Classify(Compiled, null!, Callee));
        Assert.Throws<ArgumentNullException>(() => Classifier.Classify(Compiled, Call(null), null!));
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
}
#pragma warning restore CA1859
