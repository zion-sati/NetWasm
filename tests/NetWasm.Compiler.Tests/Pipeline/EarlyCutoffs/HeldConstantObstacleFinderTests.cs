// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// Nothing tells what a static constructor that an edit brought stored before a later edit changes it.
public sealed class HeldConstantObstacleFinderTests
{
    private const int Constructor = 0x06000005;
    private const int Field = 0x04000001;
    private static readonly FieldDefinitionModel ReadOnly = new(new(new("App"), Field), default, "Count", CliValueKind.I4, IsStatic: true) { IsInitOnly = true };

    [Fact]
    public void AnUnrecordedOneOfAClassWithAReadOnlyFieldIsAnObstacle() =>
        Assert.Equal("Plain has a read-only field, and an edit brought its static constructor", Find(ReadOnly));

    [Fact]
    public void TheLastFullCompileToldWhatOneOfItsOwnStores()
    {
        Assert.Null(Find(ReadOnly, recorded: new("App", Constructor, default)));
        Assert.NotNull(Find(ReadOnly, recorded: new("App", Constructor + 1, default)));
        Assert.NotNull(Find(ReadOnly, recorded: new("Other", Constructor, default)));
    }

    [Fact]
    public void NoCodeHoldsAFieldOfAnotherKindOrOneThatThisEditAdds()
    {
        Assert.Null(Find(ReadOnly with { IsInitOnly = false }));
        Assert.Null(Find(ReadOnly with { IsStatic = false }));
        Assert.Null(Find(ReadOnly, added: [Field]));
        Assert.NotNull(Find(ReadOnly, added: [Field + 1]));
    }

    [Fact]
    public void AnotherMethodOfTheClassIsNoObstacle() => Assert.Null(Find(ReadOnly, name: "Read"));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new HeldConstantObstacleFinder();

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
    }

    private static string? Find(FieldDefinitionModel field, int[]? added = null, MethodContributionRecord? recorded = null, string name = ".cctor")
    {
        var constructor = EditedMethodFixtures.Method(Constructor).Definition with { Name = name };
        var type = new TypeDefinitionModel(constructor.DeclaringType, "", "Plain", false, [field.Key], [constructor.Key]);
        var metadata = EditedMethodFixtures.Metadata(EmissionFixtures.Fake<ITypeRepository>((_, _) => type), EmissionFixtures.Fake<IMethodRepository>((_, _) => constructor),
            fields: EmissionFixtures.Fake<IFieldRepository>((_, _) => field));
        return new HeldConstantObstacleFinder().Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs with
        {
            Previous = CompilationInputs.Empty with
            {
                Contributions = new Dictionary<string, MethodContributionRecord> { ["Another"] = recorded ?? new("App", 1, default) }.ToFrozenDictionary(),
            },
            Changes = new([new("App", AssemblyInputChange.BodiesChanged, [Constructor]) { Added = [.. added ?? []] }], 0),
        }), metadata);
    }
}
