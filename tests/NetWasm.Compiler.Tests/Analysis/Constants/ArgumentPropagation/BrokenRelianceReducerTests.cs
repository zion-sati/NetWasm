// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static PropagationFixtures;

public sealed class BrokenRelianceReducerTests
{
    private readonly ConstantReliances _reliances = new();
    private readonly ReachableProgram _program = ConstantArgumentProgramReducerTests.Program(Echo(1));

    [Fact]
    public void TheFirstTimeAMethodIsContradictedCodeIsCut()
    {
        var reducer = new BrokenRelianceReducer(_reliances, new Changing("cut"), new Changing("withdrawn"));

        Assert.Equal(["cut"], Reduce(reducer, "first"));
        Assert.Equal(["cut"], Reduce(reducer, "second"));
        Assert.Equal(["cut"], Reduce(reducer));
    }

    [Theory]
    [InlineData("first")]
    [InlineData("second", "first")]
    public void ASecondTimeItsSpecializationIsTakenBack(params string[] broken)
    {
        var cut = new Changing("cut");
        var reducer = new BrokenRelianceReducer(_reliances, cut, new Changing("withdrawn"));
        Reduce(reducer, "first");

        Assert.Equal(["withdrawn"], Reduce(reducer, broken));
        Assert.Same(_program, Assert.Single(cut.Programs));
    }

    [Fact]
    public void WhereNothingIsCutItIsTakenBackTheFirstTime()
    {
        var withdrawal = new Changing("withdrawn");

        Assert.Equal(["withdrawn"], Reduce(new(_reliances, EmptyProgramReducer.Instance, withdrawal), "first"));
        Assert.Same(_program, Assert.Single(withdrawal.Programs));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var other = EmptyProgramReducer.Instance;
        var reducer = new BrokenRelianceReducer(_reliances, other, other);

        Assert.Throws<ArgumentNullException>("reliances", () => new BrokenRelianceReducer(null!, other, other));
        Assert.Throws<ArgumentNullException>("cut", () => new BrokenRelianceReducer(_reliances, null!, other));
        Assert.Throws<ArgumentNullException>("withdrawal", () => new BrokenRelianceReducer(_reliances, other, null!));
        Assert.Throws<ArgumentNullException>("program", () => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>("roots", () => reducer.Reduce(_program, null!));
    }

    private IEnumerable<string> Reduce(BrokenRelianceReducer reducer, params string[] broken)
    {
        _reliances.Broken = [.. broken.Select(static method =>
            new BrokenReliance(method, 0, [], ImmutableDictionary<string, ImmutableHashSet<string>>.Empty, "a call it did not see"))];
        return reducer.Reduce(_program, ReachabilityRoots.Empty).Keys;
    }

    private sealed class Changing(string method) : IReachableProgramReducer
    {
        public List<ReachableProgram> Programs { get; } = [];

        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            Programs.Add(program);
            return ImmutableDictionary<string, CilMethodBody>.Empty.Add(method, Echo(1).Body);
        }
    }
}
