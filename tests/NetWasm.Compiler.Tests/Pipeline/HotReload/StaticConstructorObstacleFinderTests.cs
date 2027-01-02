// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class StaticConstructorObstacleFinderTests
{
    private const string Source = "public class C { public static int Had, Value = 5; public int Own; } public class D { public static int Other = 6; }";

    private static readonly InitialValueCode Code = new([], []);

    // Each is asked with the fields the edit adds, the others its class got since it has the constructor, and the app's assemblies.
    [Theory]
    [InlineData(null)]
    [InlineData("runs code")]
    public void TheFirstConstructorInTheWayIsNamed(string? obstacle)
    {
        using var program = new LoadedFields(Source);
        var (had, value, other) = (program.Field("Had").Key, program.Field("Value").Key, program.Field("Other").Key);
        var scopes = new List<InitialValueScope>();
        var finder = Finder(arguments =>
        {
            Assert.Same(Code, arguments[0]);
            scopes.Add((InitialValueScope)arguments[1]!);
            return scopes.Count == 2 ? obstacle : null;
        });
        var (first, second) = (program.StaticConstructor("C").Key, program.StaticConstructor("D").Key);

        Assert.Equal(obstacle, finder.Find(Request(program, [first.MetadataToken], other.MetadataToken, second.MetadataToken), [new(first, [had]), new(second, [])], program.Services));
        Assert.Equal(2, scopes.Count);
        Assert.Equal(new[] { value, program.Field("Own").Key, other }.ToHashSet(), scopes[0].New);
        Assert.Equal([other], scopes[1].New);
        Assert.Equal([program.Field("Had").DeclaringType, program.Field("Other").DeclaringType], scopes.Select(static scope => scope.Class));
        Assert.All(scopes, scope => Assert.Equal(["App"], scope.App));
        Assert.All(scopes, scope => Assert.Same(program.Services, scope.Metadata));
    }

    [Fact]
    public void OneThatTheEditLeftAloneIsNotLookedAt()
    {
        using var program = new LoadedFields(Source);
        var constructor = program.StaticConstructor("C").Key;

        Assert.Null(Finder(static _ => "asked").Find(Request(program, []), [new(constructor, [])], program.Services));
        Assert.Null(Finder(static _ => "asked").Find(Request(program, [constructor.MetadataToken]), [], program.Services));
        Assert.Equal("asked", Finder(static _ => "asked").Find(Request(program, [constructor.MetadataToken]), [new(constructor, [])], program.Services));
    }

    // It makes the object that the lambdas without captures share, which the program has had since they were there first.
    [Fact]
    public void ThatOfTheLambdasIsNotLookedAt()
    {
        using var program = new LoadedFields("public class Plain { public static int Twice(int value) { System.Func<int, int> twice = x => x * 2; return twice(value); } }");
        var constructor = program.Metadata.Methods.Single(static method => method.Key.Assembly.Name == "App" && method.Name == ".cctor").Key;

        Assert.Null(Finder(static _ => "asked").Find(Request(program, [constructor.MetadataToken]), [new(constructor, [])], program.Services));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (definitions, lambdas, code, values) = (new AddedDefinitionReader(), new LambdaClassClassifier(), Fake<IInitialValueCodeReaderFactory>(static _ => null), new InitialValueObstacleFinder([]));
        using var program = new LoadedFields(Source);
        var finder = new StaticConstructorObstacleFinder(definitions, lambdas, code, values);

        Assert.Throws<ArgumentNullException>("definitions", () => new StaticConstructorObstacleFinder(null!, lambdas, code, values));
        Assert.Throws<ArgumentNullException>("lambdas", () => new StaticConstructorObstacleFinder(definitions, null!, code, values));
        Assert.Throws<ArgumentNullException>("code", () => new StaticConstructorObstacleFinder(definitions, lambdas, null!, values));
        Assert.Throws<ArgumentNullException>("initialValues", () => new StaticConstructorObstacleFinder(definitions, lambdas, code, null!));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, [], program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Request(program, []), [], null!));
    }

    private static StaticConstructorObstacleFinder Finder(Func<object?[], object?> judge) =>
        new(new AddedDefinitionReader(), new LambdaClassClassifier(), Fake<IInitialValueCodeReaderFactory>(static _ => Fake<IInitialValueCodeReader>(static _ => Code)), Fake<IInitialValueObstacleFinder>(judge));

    private static EarlyCutoffRequest Request(LoadedFields program, int[] changed, params int[] added) => new(EmissionFixtures.Options with { HotReloadAssemblies = ["App"] },
        program.Metadata, null!, StageFixtures.Inputs with { Changes = new([new("App", AssemblyInputChange.Extended, [.. changed]) { Added = [.. added] }], 0) });

    private static T Fake<T>(Func<object?[], object?> answer) where T : class => EmissionFixtures.Fake<T>((_, arguments) => answer(arguments));
}
