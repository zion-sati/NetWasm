// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static PropagationFixtures;

public sealed class UnsettledRelianceFinderTests
{
    private const string Callee = "callee";
    private static readonly BrokenReliance Broken = new(Callee, 1, ["passer"],
        ImmutableDictionary<string, ImmutableHashSet<string>>.Empty.Add("other", ["copied", "too"]).Add("holder", ["passer"]),
        "a call it did not see");

    // The call was found in "passer"; "other" passed values seen, with "copied" and "too" in it, and "holder" with "passer".
    [Theory]
    [InlineData("passer", "copied", false, true)]
    [InlineData("passer", "copied", true, false)]
    [InlineData("other", "copied", false, false)]
    [InlineData("other", "passer", false, true)]
    [InlineData("other", "passer", true, false)]
    [InlineData("new", "copied", false, true)]
    [InlineData("holder", "passer", false, true)]
    [InlineData("holder", "passer", true, false)]
    public void ACallThatMayBeTheOneFoundKeepsIt(string caller, string inlined, bool passesSeen, bool kept)
    {
        var callers = new Callers(new ParameterCaller("other", [], true), new ParameterCaller(caller, [inlined], passesSeen));

        Assert.Equal(kept ? [Broken] : [], Find(callers, Set(7)));
        Assert.Equal([(Callee, 1)], callers.Asked);
    }

    [Fact]
    public void AMethodNoCallReachesOrThatReliesOnNothingThereIsSettled()
    {
        var callers = new Callers(new ParameterCaller("passer", [], false));

        Assert.Empty(Find(new Callers(), Set(7)));
        Assert.Empty(Find(callers, null));
        Assert.Empty(callers.Asked);
        Assert.Throws<ArgumentNullException>("callers", () => new UnsettledRelianceFinder(null!));
    }

    private static ImmutableArray<BrokenReliance> Find(Callers callers, HashSet<ScalarConstant>? seen) =>
        new UnsettledRelianceFinder(callers).Find([Broken], new(StringComparer.Ordinal) { [Callee] = [null, seen] }, [], [], [], [], []);

    private sealed class Callers(params ParameterCaller[] callers) : IParameterCallerReader
    {
        public List<(string Method, int Parameter)> Asked { get; } = [];

        public ImmutableArray<ParameterCaller> Read(string method, int parameter, HashSet<ScalarConstant> seen, ManagedMethodBody[] bodies,
            bool[] open, HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] callTargets)
        {
            Asked.Add((method, parameter));
            return [.. callers];
        }
    }
}
