// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class FoldedTypeObstacleFinderTests
{
    private const string Source = """
        public class Known { }
        public class Middle : Known { }
        public class Part { }
        public interface IAsked { }
        public interface IOf<T> { }
        public class Outer { public class Nested { } }
        public class Later : Middle { }
        public class Asked : IAsked { }
        public class Taker : IOf<Part> { }
        """;

    private static readonly ProgramItemHasher Hasher = new();

    // An object of the added type gives the program Type objects of all that its own Type names.
    [Theory]
    [InlineData("Known", "Known", ProgramItemKinds.FoldedTypes, "Known")]
    [InlineData("Known", "Known", ProgramItemKinds.Types, null)]
    [InlineData("Known", "Middle", ProgramItemKinds.FoldedTypes, null)]
    [InlineData("Later", "Middle", ProgramItemKinds.FoldedTypes, "Middle")]
    [InlineData("Later", "Known", ProgramItemKinds.FoldedTypes, "Known")]
    [InlineData("Asked", "IAsked", ProgramItemKinds.FoldedTypes, "IAsked")]
    [InlineData("Taker", "Part", ProgramItemKinds.FoldedTypes, "Part")]
    [InlineData("Taker", "IOf`1", ProgramItemKinds.FoldedTypes, "IOf`1")]
    [InlineData("Outer+Nested", "Outer", ProgramItemKinds.FoldedTypes, "Outer")]
    public void ATypeThatGivesOneWhoseComparisonsWereLeftOutIsAnObstacle(string added, string item, int kind, string? folded)
    {
        using var program = new LoadedFields(Source);
        var request = RoundFixtures.Request() with
        {
            Metadata = program.Metadata,
            Inputs = Units.EarlyCutoffFixtures.Observation(CompilationInputs.Empty with
            {
                Items = new[] { Hasher.Hash(kind, CliTypeIdentity.FromDefinition(Type(program, item)).CanonicalName) }.ToFrozenSet(),
            }, CompilationInputs.Empty),
        };

        var found = new FoldedTypeObstacleFinder(program.Service<IRuntimeTypeFactsClosurePlannerFactory>(), Hasher)
            .Find(Type(program, added), RoundFixtures.Kept(EditedMethodFixtures.Program()), request, program.Services);

        Assert.Equal(folded is null ? null : $"{CliTypeIdentity.FromDefinition(Type(program, added))} is new and gives the program a Type of " +
            $"{CliTypeIdentity.FromDefinition(Type(program, folded))}, whose comparisons were left out", found);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);
        var planners = program.Service<IRuntimeTypeFactsClosurePlannerFactory>();
        var (finder, kept, type) = (new FoldedTypeObstacleFinder(planners, Hasher), RoundFixtures.Kept(EditedMethodFixtures.Program()), Type(program, "Known"));

        Assert.Throws<ArgumentNullException>("planners", () => new FoldedTypeObstacleFinder(null!, Hasher));
        Assert.Throws<ArgumentNullException>("hasher", () => new FoldedTypeObstacleFinder(planners, null!));
        Assert.Throws<ArgumentNullException>("type", () => finder.Find(null!, kept, RoundFixtures.Request(), program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(type, kept, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(type, kept, RoundFixtures.Request(), null!));
    }

    private static TypeDefinitionModel Type(LoadedFields program, string name) =>
        program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name);
}
