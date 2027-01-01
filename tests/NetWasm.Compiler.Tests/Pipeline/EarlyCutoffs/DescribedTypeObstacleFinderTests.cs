// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class DescribedTypeObstacleFinderTests
{
    [Fact]
    public void AnArrayIsAskedAsSystemArray()
    {
        using var program = new LoadedFields("public class Added { }");
        var identities = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata);
        CliTypeIdentity Identity(string name) => identities.GetTypeIdentity(program.Metadata.Types.Single(type => type.FullName == name).Key);
        var (added, kept, request) = (Identity("Added"), RoundFixtures.Kept(), RoundFixtures.Request() with { Metadata = program.Metadata });
        var asked = new List<object?[]>();
        var bases = program.Service<ILayoutBaseTypeResolverFactory>();
        var finder = new DescribedTypeObstacleFinder(StageFixtures.Recording<IAddedTypeObstacleFinder>(asked, "an obstacle"), bases);

        foreach (var type in new[] { added, CliTypeIdentity.SzArray(added), CliTypeIdentity.Array(added, 2) }) Assert.Equal("an obstacle", finder.Find(type, kept, request, program.Services));

        Assert.Equal([added, Identity("System.Array"), Identity("System.Array")], asked.Select(static given => (CliTypeIdentity)given[0]!));
        Assert.All(asked, given => Assert.Equal([kept, request, program.Services], given[1..]));
        Assert.Throws<ArgumentNullException>("inner", () => new DescribedTypeObstacleFinder(null!, bases));
        Assert.Throws<ArgumentNullException>("bases", () => new DescribedTypeObstacleFinder(finder, null!));
        Assert.Throws<ArgumentNullException>("type", () => finder.Find(null!, kept, request, program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(added, kept, null!, program.Services));
    }
}
