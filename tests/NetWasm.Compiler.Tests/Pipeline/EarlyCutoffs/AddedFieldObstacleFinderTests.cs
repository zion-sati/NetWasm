// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.MethodLookups;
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
    public void AStaticFieldIsNoObstacle(string name) => Assert.Null(Find(name));

    [Fact]
    public void AnEditThatAddsNoneIsNotLookedAt() => Assert.Null(Find(null, asking: "Library"));

    [Theory]
    [InlineData("Own", "C")]
    [InlineData("One", "E")]
    public void AFieldMoreThanItsCodeHasIsOne(string name, string type) =>
        Assert.Equal($"{type}.{name} is new, and more than the code that names it has it", Find(name));

    [Fact]
    public void AFieldWhoseNameIsLookedUpMayBeFound() => Assert.Equal(
        "C.Shared is new, and Library may look a field up by a name an edit adds", Find("Shared", asking: "Library"));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new AddedFieldObstacleFinder(new AddedDefinitionReader(), new Lookups(null));

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
        Assert.Throws<ArgumentNullException>("definitions", () => new AddedFieldObstacleFinder(null!, new Lookups(null)));
        Assert.Throws<ArgumentNullException>("lookups", () => new AddedFieldObstacleFinder(new AddedDefinitionReader(), null!));
    }

    private static string? Find(string? name, string? asking = null)
    {
        using var program = new LoadedFields(Source);
        var changes = new CompilationInputChanges([new("App", AssemblyInputChange.Extended, [])
        {
            Added = name is null ? [0x06000009] : [program.Field(name).Key.MetadataToken],
        }], 0);
        return new AddedFieldObstacleFinder(new AddedDefinitionReader(), new Lookups(asking)).Find(
            new(EmissionFixtures.Options, program.Metadata, null!, StageFixtures.Inputs with { Changes = changes }), program.Services);
    }

    private sealed class Lookups(string? asking) : INamedMemberLookupFinder
    {
        public AssemblyIdentity? Find(IReadOnlyCollection<ManagedAssembly> assemblies, MemberLookup lookup)
        {
            Assert.Equal(MemberLookup.Field, lookup.Operation);
            Assert.Single(lookup.Names);
            return asking is null ? null : new(asking);
        }
    }
}
