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

    // A hot-reload build tells what an assembly gained from another shape; what its new methods do is looked at later.
    [Theory]
    [InlineData(0x06000002, null)]
    [InlineData(0x02000002, "App has a new type, field, property or event")]
    [InlineData(0x04000002, "App has a new type, field, property or event")]
    [InlineData(0x17000002, "App has a new type, field, property or event")]
    public void AnAssemblyMayGainMethodsAndNothingElse(int token, string? obstacle)
    {
        var bodies = Observation(Inputs(10), Inputs(11));

        Assert.Equal(obstacle, _preconditions.Unmet(bodies with
        {
            Changes = new([new("App", AssemblyInputChange.Extended, [0x06000001]) { Added = [0x06000003, token] }], 0),
        }));
    }

    // The last compile's answers have the annotations where they were.
    [Fact]
    public void MovedAnnotationsRuleItOut() =>
        Assert.Equal("nullability annotations moved in App", _preconditions.Unmet(Observation(Inputs(10), Inputs(11)) with
        {
            Changes = new([new("App", AssemblyInputChange.Reannotated, [])], 0),
        }));

    [Fact]
    public void AnalysisAcrossMethodsRulesItOut() =>
        Assert.Equal("managed optimizations analyze across methods",
            _preconditions.Unmet(Observation(Inputs(10), Inputs(11), methodLocalAnalysis: false)));

    [Fact]
    public void EditedBodiesWithMethodLocalAnalysisRuleNothingOut() =>
        Assert.Null(_preconditions.Unmet(Observation(Inputs(10), Inputs(11))));
}
