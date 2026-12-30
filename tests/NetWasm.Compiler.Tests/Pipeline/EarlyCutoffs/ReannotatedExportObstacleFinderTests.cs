// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ReannotatedExportObstacleFinderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        using System.Runtime.InteropServices.JavaScript;
        public class Outer
        {
            public static void Plain() { }
            public class Inner { [JSExport("shout")] public static string Shout(string text) => text; }
            public class Beside { public static void Alone() { } }
        }
        """);

    public void Dispose() => _program.Dispose();

    [Theory]
    [InlineData("Shout")]
    [InlineData("Inner")]
    [InlineData("Outer")]
    public void AnExportsOwnOrThoseOfATypeAroundItAreAnObstacle(string moved)
    {
        var obstacle = Find("App", Token(moved));

        Assert.StartsWith("the nullability annotations of ", obstacle, StringComparison.Ordinal);
        Assert.Contains("Shout", obstacle, StringComparison.Ordinal);
        Assert.EndsWith(" moved, and JavaScript calls it", obstacle, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Plain")]
    [InlineData("Beside")]
    [InlineData("Alone")]
    public void AnyOthersAreNone(string moved) => Assert.Null(Find("App", Token(moved)));

    [Fact]
    public void AnotherAssemblysTokensAreItsOwn() => Assert.Null(Find("CoreLib", Token("Shout")));

    [Fact]
    public void WithoutAnyNoMethodIsLookedAt() =>
        Assert.Null(new ReannotatedExportObstacleFinder().Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs with { Changes = new([new("App", AssemblyInputChange.Extended, [])], 0) }), _program.Services));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new ReannotatedExportObstacleFinder();

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
    }

    private int Token(string name) => _program.Metadata.Methods.Where(static method => method.Key.Assembly.Name == "App").Select(static method => (method.Name, method.Key))
        .Concat(_program.Metadata.Types.Where(static type => type.Key.Assembly.Name == "App").Select(static type => (type.Name, type.Key)))
        .Single(definition => definition.Name.Split('+', '/', '.')[^1] == name).Key.MetadataToken;

    private string? Find(string assembly, params int[] moved) => new ReannotatedExportObstacleFinder().Find(
        new(EmissionFixtures.Options, _program.Metadata, null!, StageFixtures.Inputs with { Changes = new([new(assembly, AssemblyInputChange.BodiesChanged, []) { Reannotated = [.. moved] }], 0) }), _program.Services);
}
