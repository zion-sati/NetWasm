// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class HeldDelegateTargetRewriterTests
{
    private static readonly CilMethodBody Reads = Body(Method("Owner", 1, 1, returns: false),
        Argument(0, 0), Row(CilOperation.Pop, 1), Row(CilOperation.LoadLocal, 0, new CilOperand.Index(3)),
        Row(CilOperation.LoadField, 1, new CilOperand.Entity(new EntityKey(Assembly, 0x04000009))), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

    // The read takes no instruction of its own any more, and every offset stays.
    [Fact]
    public void AReadLoadsWhatTheDelegateWasMadeOver()
    {
        var rewritten = new HeldDelegateTargetRewriter(new Found(new() { [3] = 0 })).Rewrite(Reads);

        Assert.Equal(CilOperation.LoadArgument, rewritten.Instructions[2].Operation);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[2].Operand);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[3].Operation);
        Assert.Equal(new CilOperand.None(), rewritten.Instructions[3].Operand);
        Assert.Equal(Reads.Instructions.Select(static instruction => instruction.Offset),
            rewritten.Instructions.Select(static instruction => instruction.Offset));
        Assert.Equal(Reads.Instructions.Where(static (_, index) => index is not (2 or 3)),
            rewritten.Instructions.Where(static (_, index) => index is not (2 or 3)));
    }

    [Fact]
    public void ABodyWithNoSuchReadIsTheSame() => Assert.Same(Reads, new HeldDelegateTargetRewriter(new Found([])).Rewrite(Reads));

    [Fact]
    public void PartsAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetRewriter(new Found([])).Rewrite(null!));
    }

    private sealed class Found(Dictionary<int, int> reads) : IHeldDelegateTargetFinder
    {
        public IReadOnlyDictionary<int, int> Find(CilMethodBody body) => reads;
    }
}
