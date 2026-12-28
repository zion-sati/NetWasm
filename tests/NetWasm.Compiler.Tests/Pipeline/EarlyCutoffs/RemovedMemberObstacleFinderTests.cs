// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class RemovedMemberObstacleFinderTests
{
    private const string Source = "public class Plain; public enum Kind { One }";
    private const int Field = 0x04000009, Method = 0x06000009, Property = 0x17000009, Event = 0x14000009, Gone = 0x02000009;

    [Theory]
    [InlineData(Field)]
    [InlineData(Method)]
    [InlineData(Property)]
    [InlineData(Event)]
    public void AnUnusedMemberIsNoObstacle(int token) => Assert.Null(Find("Plain", token));

    [Fact]
    public void AnEnumStillShowsItsMembersName() => Assert.Equal("Kind.Two was removed, and the app can still show its name", Find("Kind", Field));

    [Fact]
    public void NothingShowsAMemberOfATypeThatIsGoneToo() => Assert.Null(Find(null, Field));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new RemovedMemberObstacleFinder();

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
    }

    // Two of a type, or of one that is gone.
    private static string? Find(string? type, int token)
    {
        using var program = new LoadedFields(Source);
        var owner = type is null ? Gone : program.Metadata.Types.Single(one => one.Key.Assembly.Name == "App" && one.Name == type).Key.MetadataToken;
        RemovedDefinition member = new(token, "Two", owner, type ?? "Lost");
        var changes = new CompilationInputChanges([new("App", AssemblyInputChange.BodiesChanged, [])
        {
            Removed = type is null ? [member, new(Gone, "Lost", Gone, "Lost")] : [member],
        }], 0);
        return new RemovedMemberObstacleFinder().Find(
            new(EmissionFixtures.Options, program.Metadata, null!, StageFixtures.Inputs with { Changes = changes }), program.Services);
    }
}
