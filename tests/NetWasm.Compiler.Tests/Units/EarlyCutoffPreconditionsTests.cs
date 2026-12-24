// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Units;

using static EarlyCutoffFixtures;

// What the early cutoff needs before the edited methods' contributions matter.
public sealed class EarlyCutoffPreconditionsTests
{
    private readonly EarlyCutoffPreconditions _preconditions = new();

    [Fact]
    public void RejectsAMissingObservation() => Assert.Throws<ArgumentNullException>(() => _preconditions.Unmet(null!));

    [Fact]
    public void ItNeedsAnEarlierCompile() =>
        Assert.Equal("no earlier compile", _preconditions.Unmet(Observation(CompilationInputs.Empty, Inputs(10))));

    [Fact]
    public void AnAssemblyThatChangedShapeRulesItOut()
    {
        var before = Inputs(10);
        var after = new CompilationInputs([new("App", new(9, 9), new(new(2, 2), Bodies(10)))]);

        Assert.Equal("an assembly was added, removed or changed shape", _preconditions.Unmet(Observation(before, after)));
    }

    [Fact]
    public void AnAssemblyAddedRulesItOut() =>
        Assert.Equal("an assembly was added, removed or changed shape",
            _preconditions.Unmet(Observation(Inputs(10), new CompilationInputs([.. Inputs(10).Assemblies, new("Other", new(1, 1), new(Shape, Bodies(1)))]))));

    [Fact]
    public void AnalysisAcrossMethodsRulesItOut() =>
        Assert.Equal("managed optimizations analyze across methods",
            _preconditions.Unmet(Observation(Inputs(10), Inputs(11), methodLocalAnalysis: false)));

    [Fact]
    public void EditedBodiesWithMethodLocalAnalysisRuleNothingOut() =>
        Assert.Null(_preconditions.Unmet(Observation(Inputs(10), Inputs(11))));
}
