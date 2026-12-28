// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class UnreadClosureDelegateRewriterTests
{
    // Two places, of two instructions each: the first is popped past a nop, the second is called.
    private static readonly CilMethodBody Code = Body(Method("Owner", 1, 2, returns: false),
        Argument(0, 0), Argument(1, 1), Row(CilOperation.Nop, 1), Row(CilOperation.Pop, 1),
        Argument(0, 0), Argument(1, 1), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)), Row(CilOperation.Return, 0));

    [Fact]
    public void ADelegateThatIsPoppedIsNotTaken()
    {
        var rewritten = new UnreadClosureDelegateRewriter(new Caches(new(0, 1, 1, 2), new(4, 5, 5, 6))).Rewrite(Code);

        Assert.Equal([(CilOperation.LoadNull, new CilOperand.None()), (CilOperation.Nop, new CilOperand.None())],
            rewritten.Instructions[..2].Select(static instruction => (instruction.Operation, instruction.Operand)));
        Assert.Equal(Code.Instructions[2..], rewritten.Instructions[2..]);
        Assert.Equal(Code.Instructions.Select(static instruction => instruction.Offset), rewritten.Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void ADelegateThatIsUsedStays()
    {
        Assert.Same(Code, new UnreadClosureDelegateRewriter(new Caches(new ClosureDelegateCache(4, 5, 5, 6))).Rewrite(Code));
        Assert.Same(Code, new UnreadClosureDelegateRewriter(new Caches()).Rewrite(Code));
        // Nothing but nops after it.
        var end = Code with { Instructions = Code.Instructions[..3] };
        Assert.Same(end, new UnreadClosureDelegateRewriter(new Caches(new ClosureDelegateCache(0, 1, 1, 2))).Rewrite(end));
    }

    [Fact]
    public void PartsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("caches", () => new UnreadClosureDelegateRewriter(null!));
        Assert.Throws<ArgumentNullException>("body", () => new UnreadClosureDelegateRewriter(new Caches()).Rewrite(null!));
    }

    private sealed class Caches(params ClosureDelegateCache[] caches) : IClosureDelegateCacheFinder
    {
        public ImmutableArray<ClosureDelegateCache> Find(CilMethodBody body) => [.. caches];
    }
}
