// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class RemovedCallKeeperTests
{
    private static readonly RemovedCallKeeper Keeper = new();

    [Fact]
    public void LeavesARewriteThatStillMakesEveryCall()
    {
        var body = Echo(1);
        var started = new MethodCalls(body, [Call(Static(2), Int(1))], Targets([0]));
        var rewritten = new MethodCalls(body, [Call(Static(2), Int(7))], Targets([0]));

        Assert.Same(rewritten, Keeper.Keep(started, rewritten));
    }

    [Fact]
    public void KeepsTheCallsARewriteRemovedForTheTargetsThatLostOne()
    {
        var body = Echo(1);
        var first = Call(Static(2), Int(1));
        var second = Call(Static(3), Int(2));
        var unfollowed = Call(Static(4), Int(3));
        var virtualCall = Call(Static(5), Int(4));
        var rewrittenFirst = Call(Static(2), Int(7));
        var rewrittenSecond = Call(Static(3), Int(8));
        var started = new MethodCalls(body, [first, second, unfollowed, virtualCall], Targets([0], [1], null, [2, 3]));
        var rewritten = new MethodCalls(body, [rewrittenFirst, rewrittenSecond, unfollowed], Targets([0], [2], null));

        var kept = Keeper.Keep(started, rewritten);

        Assert.Equal([rewrittenFirst, rewrittenSecond, unfollowed, second, virtualCall], kept.Calls);
        Assert.Equal([[0], [2], null, [1], [3]], kept.Targets);
    }

    [Fact]
    public void KeepsEveryCallWhereTheRewriteCopiedAMethodIn()
    {
        var body = Echo(1);
        var inlined = Built(body.Method, body.Body with { InlinedMethods = ["another"] });
        var first = Call(Static(2), Int(1));
        var again = Call(Static(2), Int(7));

        var kept = Keeper.Keep(new(body, [first], Targets([0])), new(inlined, [again], Targets([0])));

        Assert.Equal([first, again], kept.Calls);
        Assert.Equal(2, kept.Targets.Length);
        Assert.Same(inlined, kept.Body);
    }
}
