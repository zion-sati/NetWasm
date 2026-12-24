// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

public sealed class RepeatedReadDeciderTests
{
    [Fact]
    public void ALocalTheBodyNeverWritesReadsTheSame() => Assert.True(Decide(code => code.Local(CilOperation.LoadLocal, 4)));

    [Fact]
    public void ALocalWrittenEarlierInTheIterationReadsTheSame() =>
        Assert.True(Decide(code => code.Local(CilOperation.StoreLocal, 4).Local(CilOperation.LoadLocal, 4)));

    [Fact]
    public void ALocalWrittenOnlyLaterReadsTheIterationBefore()
    {
        Assert.False(Decide(code => code.Local(CilOperation.LoadLocal, 4).Local(CilOperation.StoreLocal, 4)));
        Assert.False(Decide(code => code.Local(CilOperation.LoadLocal, 4).Local(CilOperation.StoreLocal, 4).Local(CilOperation.LoadLocal, 4)));
    }

    // The counter's own increment and test are not the body's.
    [Fact]
    public void OnlyTheBodyIsRead() => Assert.True(Decide(code => code.Op(CilOperation.Nop)));

    [Fact]
    public void ABodyIsRequired() =>
        Assert.Throws<ArgumentNullException>("body", () => new RepeatedReadDecider().ReadsTheSame(null!, default));

    private static bool Decide(Func<CilBuilder, CilBuilder> write)
    {
        var (body, loop) = IdempotentLoopFixture.Counted(write);
        return new RepeatedReadDecider().ReadsTheSame(body, loop);
    }
}
