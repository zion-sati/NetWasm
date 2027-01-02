// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static LoopLayouts;

public sealed class LoopStoreForwardersTests
{
    [Fact]
    public void EachForwarderTakesWhatTheOneBeforeLeaves()
    {
        var body = Body([], Op(CilOperation.Return)) with { MaxStack = 0 };

        Assert.Equal(12, new LoopStoreForwarders(new Digit(1), new Digit(2)).Rewrite(body).MaxStack);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new LoopStoreForwarders(null!));
        Assert.Throws<ArgumentNullException>(() => new LoopStoreForwarders().Rewrite(null!));
    }

    // Appends a digit to the body's stack depth, to show the order.
    private sealed class Digit(int digit) : ILoopStoreForwarder
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body with { MaxStack = body.MaxStack * 10 + digit };
    }
}
