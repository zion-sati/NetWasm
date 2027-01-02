// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class WithdrawnSpecializationReducerTests
{
    private readonly ConstantReliances _reliances = new();
    private readonly Reading _reading = new();

    [Fact]
    public void AMethodGetsItsOwnBodyBackOnce()
    {
        ManagedMethodBody[] bodies = [Echo(1), Echo(2)];
        var name = bodies[1].Method.CanonicalName;
        _reliances.Relied.Add(bodies[0].Method.CanonicalName, [null]);
        _reliances.Relied.Add(name, [[new ScalarConstant.Int32(1)], [new ScalarConstant.Int32(2)]]);
        _reliances.Broken = [Broken(name, 0), Broken(name, 1)];
        var reducer = new WithdrawnSpecializationReducer(_reliances, _reading);

        var changed = Assert.Single(reducer.Reduce(Program(bodies), ReachabilityRoots.Empty));

        Assert.Equal(name, changed.Key);
        Assert.Same(_reading.Own, changed.Value);
        var request = Assert.Single(_reading.Requests);
        Assert.Same(bodies[1].Method, request.Method);
        Assert.Null(request.RewrittenBody);
        Assert.Equal([name], _reliances.Withdrawn);
        Assert.Equal([bodies[0].Method.CanonicalName], _reliances.Relied.Keys);
        Assert.Empty(_reliances.Broken);
        Assert.Empty(reducer.Reduce(Program(bodies), ReachabilityRoots.Empty));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var reducer = new WithdrawnSpecializationReducer(_reliances, _reading);

        Assert.Throws<ArgumentNullException>("reliances", () => new WithdrawnSpecializationReducer(null!, _reading));
        Assert.Throws<ArgumentNullException>("analyzer", () => new WithdrawnSpecializationReducer(_reliances, null!));
        Assert.Throws<ArgumentNullException>("program", () => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>("roots", () => reducer.Reduce(Program(Echo(1)), null!));
    }

    private static ReachableProgram Program(params ManagedMethodBody[] bodies) => new(null,
        bodies.ToImmutableDictionary(static body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    private static BrokenReliance Broken(string method, int parameter) =>
        new(method, parameter, [], ImmutableDictionary<string, ImmutableHashSet<string>>.Empty, "a call it did not see");

    private sealed class Reading : IReachableMethodAnalyzer
    {
        public CilMethodBody? Own { get; private set; }
        public List<ReachableMethodRequest> Requests { get; } = [];

        public ReachableMethodAnalysis Analyze(ReachableMethodRequest request)
        {
            Requests.Add(request);
            Own = Bodied(request.Method, At(0, CilOperation.LoadArgument, 0), Instruction(1, CilOperation.Return)).Body;
            return new RewrittenAnalyzer().Analyze(request with { RewrittenBody = Own });
        }
    }
}
