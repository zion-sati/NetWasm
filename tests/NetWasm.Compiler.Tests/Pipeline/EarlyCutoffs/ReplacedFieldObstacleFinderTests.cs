// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ReplacedFieldObstacleFinderTests
{
    private const string Source = "public class Plain { public static long Count; public long Own; public const long Fixed = 3; public static void Read() { } } public class Other { public static long Many; public static int Auto { get; set; } public static System.Func<int, int> Add() => static x => x; }";
    private const int Removed = 0x04000099;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStaticFieldInPlaceOfOneOfItsNameIsOne(bool returned) =>
        Assert.Equal("Plain.Count is declared in another way now, and the app has it as it was", Find("Count", "Count", returned: returned));

    [Fact]
    public void TheFieldBehindAStaticPropertyIsOne() =>
        Assert.Equal("Other.Auto is declared in another way now, and the app has it as it was", Find("<Auto>k__BackingField", "<Auto>k__BackingField", "Other"));

    [Fact]
    public void ACachedLambdaIsNone()
    {
        using var program = new LoadedFields(Source);
        var cache = program.Fields.Single(static field => field.Name.StartsWith("<>9__", StringComparison.Ordinal));
        var changes = new CompilationInputChanges([new("App", AssemblyInputChange.Extended, [])
        {
            Added = [cache.Key.MetadataToken],
            Removed = [new(Removed, cache.Name, cache.DeclaringType.MetadataToken, "<>c")],
        }], 0);

        Assert.Null(new ReplacedFieldObstacleFinder().Find(new(EmissionFixtures.Options, program.Metadata, null!, StageFixtures.Inputs with { Changes = changes }), program.Services));
    }

    // An object's layout has the instance field, and the code that reads a constant its value.
    [Theory]
    [InlineData("Own", "Own", "Plain", Removed)]
    [InlineData("Fixed", "Fixed", "Plain", Removed)]
    [InlineData("Count", "Another", "Plain", Removed)]
    [InlineData("Many", "Many", "Plain", Removed)]
    [InlineData("Count", "Count", "Plain", 0x17000099)]
    public void NothingElseIs(string added, string removed, string owner, int token) => Assert.Null(Find(added, removed, owner, token));

    [Fact]
    public void AMethodOfTheNameIsNoField()
    {
        using var program = new LoadedFields(Source);
        Assert.Null(Find(program, "Read", program.Metadata.Methods.Single(static method => method.Name == "Read" && method.Key.Assembly.Name == "App").Key.MetadataToken, "Plain", Removed, false));
    }

    [Fact]
    public void AnEditThatRemovesNothingHasNone() =>
        Assert.Null(new ReplacedFieldObstacleFinder().Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), EditedMethodFixtures.Metadata()));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new ReplacedFieldObstacleFinder();

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
    }

    private static string? Find(string added, string removed, string owner = "Plain", int token = Removed, bool returned = false)
    {
        using var program = new LoadedFields(Source);
        return Find(program, removed, program.Field(added).Key.MetadataToken, owner, token, returned);
    }

    private static string? Find(LoadedFields program, string removed, int added, string owner, int token, bool returned)
    {
        var type = program.Metadata.Types.Single(one => one.Key.Assembly.Name == "App" && one.Name == owner).Key.MetadataToken;
        ImmutableArray<int> tokens = [added];
        var changes = new CompilationInputChanges([new("App", AssemblyInputChange.Extended, [])
        {
            Added = returned ? [] : tokens,
            Returned = returned ? tokens : [],
            Removed = [new(token, removed, type, owner)],
        }], 0);
        return new ReplacedFieldObstacleFinder().Find(new(EmissionFixtures.Options, program.Metadata, null!, StageFixtures.Inputs with { Changes = changes }), program.Services);
    }
}
