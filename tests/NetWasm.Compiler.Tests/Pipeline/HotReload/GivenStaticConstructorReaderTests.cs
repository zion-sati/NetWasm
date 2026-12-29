// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class GivenStaticConstructorReaderTests
{
    private const string Source = "public class C { public static int Had, Value = 5; public int Own; } public class D { public static int Other = 6; }";

    // An object's field is no static one, and the edit's own is not one the class had, also if an earlier edit took it away.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFirstOneIsHeldWithTheStaticFieldsItsClassHad(bool returned)
    {
        using var program = new LoadedFields(Source);
        var constructor = program.StaticConstructor("C");

        int[] own = [program.Field("Value").Key.MetadataToken];

        var given = Assert.Single(ReadChange(program, [constructor], [], new("App", AssemblyInputChange.Extended, []) { Added = [.. returned ? [] : own], Returned = [.. returned ? own : []] }, constructor));

        Assert.Equal(constructor.Key, given.Constructor);
        Assert.Equal([program.Field("Had").Key], given.Fields);
    }

    // One that the class still has keeps the fields of its own edit, and one that is given again takes those of now.
    [Fact]
    public void OneOfAnEarlierEditIsHeldAsItWasUntilItGoes()
    {
        using var program = new LoadedFields(Source);
        var (constructor, other) = (program.StaticConstructor("C"), program.StaticConstructor("D"));
        GivenStaticConstructor earlier = new(constructor.Key, []), second = new(other.Key, []);

        Assert.Equal([earlier, second], Read(program, [], [earlier, second], [], constructor, other));
        Assert.Equal([second], Read(program, [], [earlier, second], [], other));
        Assert.Empty(Read(program, [], [earlier], null));
        Assert.Empty(new GivenStaticConstructorReader(First([]), new AddedDefinitionReader()).Read(StageFixtures.Inputs with { Current = new([new("App", default, null)]) }, [earlier], program.Services));
        var again = Read(program, [constructor], [earlier, second], [], constructor, other);
        Assert.Equal([second.Constructor, constructor.Key], again.Select(static given => given.Constructor));
        Assert.Equal([program.Field("Had").Key, program.Field("Value").Key], again[1].Fields);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (first, definitions) = (First([]), new AddedDefinitionReader());
        var reader = new GivenStaticConstructorReader(first, definitions);

        Assert.Throws<ArgumentNullException>("first", () => new GivenStaticConstructorReader(null!, definitions));
        Assert.Throws<ArgumentNullException>("definitions", () => new GivenStaticConstructorReader(first, null!));
        Assert.Throws<ArgumentNullException>("inputs", () => reader.Read(null!, [], EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(StageFixtures.Inputs, [], null!));
    }

    private static ImmutableArray<GivenStaticConstructor> Read(LoadedFields program, MethodDefinitionModel[] first, ImmutableArray<GivenStaticConstructor> last, int[]? added,
        params MethodDefinitionModel[] bodies) =>
        ReadChange(program, first, last, added is null ? null : new AssemblyInputDelta("App", AssemblyInputChange.Extended, []) { Added = [.. added] }, bodies);

    private static ImmutableArray<GivenStaticConstructor> ReadChange(LoadedFields program, MethodDefinitionModel[] first, ImmutableArray<GivenStaticConstructor> last, AssemblyInputDelta? change,
        params MethodDefinitionModel[] bodies) =>
        new GivenStaticConstructorReader(First(first), new AddedDefinitionReader()).Read(StageFixtures.Inputs with
        {
            Current = change is null ? CompilationInputs.Empty : new([new("App", default,
                new(default, bodies.ToFrozenDictionary(static method => method.Key.MetadataToken, static _ => new InputFingerprint(1, 1))))]),
            Changes = new([.. change is null ? [] : new[] { change }], 0),
        }, last, program.Services);

    private static IFirstStaticConstructorReader First(MethodDefinitionModel[] first) =>
        EmissionFixtures.Fake<IFirstStaticConstructorReader>((_, _) => first.ToImmutableArray());
}
