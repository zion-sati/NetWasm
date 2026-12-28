// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedPropertyObstacleFinderTests
{
    private const string Source = """
        public class C { public int Read => 4; public int Written { set { } } public event System.Action Raised; }
        """;

    [Theory]
    [InlineData("Read", "get_Read")]
    [InlineData("Written", "set_Written")]
    [InlineData("Raised", "add_Raised")]
    public void OneOfATypeThatWasThereIsAnObstacle(string name, string accessor)
    {
        var obstacle = Find(name);

        Assert.Contains(accessor, obstacle, StringComparison.Ordinal);
        Assert.EndsWith("is of a new property or event", obstacle, StringComparison.Ordinal);
        Assert.Null(Find(name, addsType: true));
    }

    [Fact]
    public void AnEditThatAddsNoneHasNoObstacle() => Assert.Null(Find("None"));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new AddedPropertyObstacleFinder(new AddedDefinitionReader());

        Assert.Throws<ArgumentNullException>("definitions", () => new AddedPropertyObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
    }

    private static string? Find(string name, bool addsType = false)
    {
        using var program = new LoadedFields(Source);
        var reader = program.Metadata.Assemblies.Single(static assembly => assembly.Identity.Name == "App").Reader;
        int[] added =
        [
            .. reader.PropertyDefinitions.Where(property => reader.GetString(reader.GetPropertyDefinition(property).Name) == name).Select(static property => MetadataTokens.GetToken(property)),
            .. reader.EventDefinitions.Where(raised => reader.GetString(reader.GetEventDefinition(raised).Name) == name).Select(static raised => MetadataTokens.GetToken(raised)),
            .. program.Metadata.Types.Where(type => addsType && type.Key.Assembly.Name == "App" && type.Name == "C").Select(static type => type.Key.MetadataToken),
        ];
        return new AddedPropertyObstacleFinder(new AddedDefinitionReader()).Find(new(EmissionFixtures.Options, program.Metadata, null!, StageFixtures.Inputs with
        {
            Changes = new([new("App", AssemblyInputChange.Extended, []) { Added = [.. added] }], 0),
        }), program.Services);
    }
}
