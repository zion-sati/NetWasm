// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedFieldObstacleFinderTests
{
    private const string Source = """
        public class C { public static int Shared; public const int Constant = 4; public int Own; }
        public enum E { One }
        """;

    [Theory]
    [InlineData("Shared")]
    [InlineData("Constant")]
    // The members of an enum, whose tables are made again (EnumTablePlacer).
    [InlineData("One")]
    public void AStaticFieldIsNoObstacle(string name) => Assert.Null(Find(name));

    // Its accesses find the value beside the object.
    [Fact]
    public void AFieldBesideTheObjectsIsNoObstacle() => Assert.Null(Find("Own", isBesideObject: true));

    [Theory]
    [InlineData("Own", "C")]
    [InlineData("One", "E")]
    [InlineData("Shared", "C")]
    public void AFieldOfANewTypeIsNoObstacle(string name, string type) => Assert.Null(Find(name, addedType: type));

    [Fact]
    public void AnEditThatAddsNoneIsNotLookedAt() => Assert.Null(Find(null));

    [Fact]
    public void AFieldMoreThanItsCodeHasIsOne() => Assert.Equal("C.Own is new, and more than the code that names it has it", Find("Own"));

    // The program may have objects of a type that comes back.
    [Fact]
    public void AFieldOfATypeThatComesBackIsOne() =>
        Assert.Equal("C.Own is new, and more than the code that names it has it", Find("Own", returnedType: "C"));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new AddedFieldObstacleFinder(new AddedDefinitionReader());

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
        Assert.Throws<ArgumentNullException>("definitions", () => new AddedFieldObstacleFinder(null!));
    }

    private static string? Find(string? name, string? addedType = null, string? returnedType = null, bool isBesideObject = false)
    {
        using var program = new LoadedFields(Source);
        var changes = new CompilationInputChanges([new("App", AssemblyInputChange.Extended, [])
        {
            Added = [name is null ? 0x06000009 : program.Field(name).Key.MetadataToken,
                .. program.Metadata.Types.Where(type => type.Key.Assembly.Name == "App" && type.Name == addedType).Select(static type => type.Key.MetadataToken)],
            Returned = [.. program.Metadata.Types.Where(type => type.Key.Assembly.Name == "App" && type.Name == returnedType).Select(static type => type.Key.MetadataToken)],
        }], 0);
        return new AddedFieldObstacleFinder(new AddedDefinitionReader()).Find(
            new(EmissionFixtures.Options, program.Metadata, null!, StageFixtures.Inputs with { Changes = changes }), new(program.Services.Types,
                new Fields(program.Services.Fields, isBesideObject), program.Services.Methods, program.Services.Symbols, program.Services.TypeClassifier, null!, new(static () => null!))
            { RemainingTypes = new HashSet<EntityKey>() });
    }

    private sealed class Fields(IFieldRepository inner, bool isBesideObject) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => inner.GetField(key) with { IsBesideObject = isBesideObject };
    }
}
