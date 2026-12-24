// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class HeldDelegateCallRewriterTests
{
    private static readonly MethodInstanceModel Target = Method("Target", 50, 2);
    private static readonly EntityKey TargetField = new(Assembly, 0x04000009);

    // The local's load goes when the method takes no target; otherwise the target is read from the delegate, and unboxed
    // for a method of a value type.
    [Theory]
    [InlineData(false, false, new[] { CilOperation.Nop })]
    [InlineData(true, false, new[] { CilOperation.LoadLocal, CilOperation.LoadField })]
    [InlineData(true, true, new[] { CilOperation.LoadLocal, CilOperation.LoadField, CilOperation.Unbox })]
    public void TheMethodIsCalledWithTheTargetItTakes(bool takesTarget, bool ofValueType, CilOperation[] receiver)
    {
        var direct = new KnownDelegateCall(Target, takesTarget ? TargetField : null, ofValueType ? Point : null);

        var rewritten = new HeldDelegateCallRewriter(new Calls(new HeldDelegateCall(0, 3, direct))).Rewrite(Invokes()).Instructions;

        Assert.Equal([.. receiver, CilOperation.LoadNull, CilOperation.LoadNull, CilOperation.Call, CilOperation.Pop, CilOperation.Return],
            rewritten.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.MethodInstance(Target), rewritten[receiver.Length + 2].Operand);
        if (takesTarget) Assert.Equal(new CilOperand.Entity(TargetField), rewritten[1].Operand);
        if (ofValueType) Assert.Equal(new CilOperand.TypeIdentity(Point), rewritten[2].Operand);
    }

    [Fact]
    public void AMethodThatNeverReadsItsTargetTakesNull()
    {
        var rewritten = new HeldDelegateCallRewriter(new Calls(new HeldDelegateCall(0, 3, new(Target, TargetField, ReadsTarget: false))))
            .Rewrite(Invokes()).Instructions;

        Assert.Equal([CilOperation.LoadNull, CilOperation.LoadNull, CilOperation.LoadNull, CilOperation.Call, CilOperation.Pop, CilOperation.Return],
            rewritten.Select(static instruction => instruction.Operation));
        Assert.IsType<CilOperand.None>(rewritten[0].Operand);
    }

    [Fact]
    public void ABodyWithoutSuchACallIsKept()
    {
        var body = Invokes();

        Assert.Same(body, new HeldDelegateCallRewriter(new Calls()).Rewrite(body));
    }

    [Fact]
    public void TheFinderAndTheBodyAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateCallRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateCallRewriter(new Calls()).Rewrite(null!));
    }

    private static CilMethodBody Invokes() => Body(Method("Owner", 1, 1, returns: false),
        Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)), Row(CilOperation.LoadNull, 1), Row(CilOperation.LoadNull, 2),
        KnownArgumentTestKit.Calls(CilOperation.CallVirtual, Invoke, 3), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

    private sealed class Calls(params HeldDelegateCall[] calls) : IHeldDelegateCallFinder
    {
        public ImmutableArray<HeldDelegateCall> Find(CilMethodBody body) => [.. calls];
    }
}
