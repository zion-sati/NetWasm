// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DeadValues;

using static EffectFreeTestSupport;

// Each body, ordinary or constructed, adds the effect-free methods it calls directly to its record and is optimized
// again; a body whose record names them already, or that calls none, is left as it is.
public sealed class EffectFreeCallProgramReducerTests
{
    private static readonly MethodInstanceModel Free = Method(10);
    private static readonly MethodInstanceModel Busy = Method(11);
    private static readonly MethodInstanceModel Caller = Method(1);
    private static readonly MethodInstanceModel Constructed = Method(2);

    [Fact]
    public void CallerRecordsItsEffectFreeCalleesAndIsOptimizedAgain()
    {
        var reduced = Reduce([Free.CanonicalName], Program([Calling(Caller, [])], [Calling(Constructed, [])]));

        Assert.Equal([Caller.CanonicalName, Constructed.CanonicalName], reduced.Keys.Order(StringComparer.Ordinal));
        Assert.All(reduced.Values, body => Assert.Equal([Free.CanonicalName], body.EffectFreeCallees));
        Assert.All(reduced.Values, body => Assert.True(body.OptimizesAgain));
    }

    // A name the body no longer calls stays: dropping it would cost a round for nothing.
    [Fact]
    public void RecordGrowsAndKeepsWhatItNamed()
    {
        var reduced = Assert.Single(Reduce([Free.CanonicalName], Program([Calling(Caller, ["Gone"])])));

        Assert.Equal(["Gone", Free.CanonicalName], reduced.Value.EffectFreeCallees.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("recorded")]
    [InlineData("calls none")]
    [InlineData("none found")]
    public void BodyLeftAlone(string shape)
    {
        var program = Program([Calling(Caller, shape == "recorded" ? [Free.CanonicalName] : [], shape == "calls none" ? Busy : Free)]);

        Assert.Empty(Reduce(shape == "none found" ? [] : [Free.CanonicalName], program));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var reducer = new EffectFreeCallProgramReducer(new Finder([]), new DirectCallReader());
        Assert.Throws<ArgumentNullException>(() => new EffectFreeCallProgramReducer(null!, new DirectCallReader()));
        Assert.Throws<ArgumentNullException>(() => new EffectFreeCallProgramReducer(new Finder([]), null!));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(Program([]), null!));
    }

    private static ImmutableDictionary<string, CilMethodBody> Reduce(string[] free, ReachableProgram program) =>
        new EffectFreeCallProgramReducer(new Finder(free), new DirectCallReader()).Reduce(program, ReachabilityRoots.Empty);

    // static int M(int a, int b) => Callee(a, b) + Busy(a, b), its record holding the names given.
    private static ManagedMethodBody Calling(MethodInstanceModel method, string[] recorded, MethodInstanceModel? callee = null) =>
        Body(method, [Arg(0), Arg(1), Call(callee ?? Free), Arg(0), Arg(1), Call(Busy), Op(CilOperation.Add), Op(CilOperation.Return)],
            effectFreeCallees: [.. recorded]);

    private sealed class Finder(string[] free) : IEffectFreeMethodFinder
    {
        public ImmutableHashSet<string> Find(IReadOnlyList<ManagedMethodBody> bodies) => [.. free];
    }
}
