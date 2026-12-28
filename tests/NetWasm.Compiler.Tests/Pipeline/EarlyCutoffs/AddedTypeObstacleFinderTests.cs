// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedTypeObstacleFinderTests
{
    [Theory]
    [InlineData("class Added { int number; string text; Added(int value) { number = value; } int Twice() => number * 2; static int Zero() => 0; }", null)]
    [InlineData("struct Added { int number; string text; int Twice() => number * 2; }", null)]
    [InlineData("static class Added { static int Zero() => 0; }", null)]
    [InlineData("interface Added { }", "is an interface")]
    [InlineData("enum Added { One }", "is an enum")]
    [InlineData("delegate void Added();", "is a delegate")]
    [InlineData("ref struct Added { }", "is a ref struct")]
    [InlineData("class Added : Known { }", null)]
    [InlineData("class Added { static int number = 5; static Added() { } }", null)]
    [InlineData("class Added { public virtual int Number() => 1; }", null)]
    [InlineData("class Added { public override string ToString() => null; }", null)]
    [InlineData("class Added { ~Added() { } }", "has a finalizer")]
    [InlineData("struct Added { public override string ToString() => null; }", null)]
    [InlineData("abstract class Added : IKnown { }", null)]
    [InlineData("struct Added : IKnown { }", null)]
    [InlineData("class Added : Known { } public class Closed { ~Closed() { } } class Other : Closed { }", null)]
    [InlineData("class Added : Closed { } public class Closed { ~Closed() { } }", "has a finalizer")]
    public void AKindThatNeedsMoreThanCasesAndAnEntryIsAnObstacle(string source, string? reason)
    {
        using var program = new LoadedFields("public class Known { } public interface IKnown { } " + source);
        var type = program.Metadata.Types.Single(static type => type.Key.Assembly.Name == "App" && type.Name.StartsWith("Added", StringComparison.Ordinal));

        var found = Finder(program).Find(type, Kept(type), Request(program), program.Services);

        Assert.Equal(reason is null ? null : $"{program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata).GetTypeIdentity(type.Key)} is new and {reason}", found);
    }

    // Its module initializer has not run, for one.
    [Fact]
    public void ATypeOfAnAssemblyTheProgramHasNoCodeOfIsAnObstacle()
    {
        using var program = new LoadedFields("public class Added { }");
        var type = program.Metadata.Types.Single(static type => type.Key.Assembly.Name == "App" && type.Name == "Added");

        Assert.EndsWith("is new and is the first use of its assembly", Finder(program).Find(type, RoundFixtures.Kept(EditedMethodFixtures.Program()), Request(program), program.Services),
            StringComparison.Ordinal);
    }

    // A program that has a method of the assembly.
    private static KeptCompilation Kept(TypeDefinitionModel type) => RoundFixtures.Kept(EditedMethodFixtures.Program() with
    {
        DirectMethods = new Dictionary<EntityKey, string> { [new(type.Key.Assembly, 0x06000001)] = "" },
    });

    private static EarlyCutoffRequest Request(LoadedFields program) => RoundFixtures.Request() with { Metadata = program.Metadata };

    private static AddedTypeObstacleFinder Finder(LoadedFields program) =>
        new(program.Service<IFinalizerResolverFactory>(), program.Service<ITypeIdentityResolverFactory>());

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields("public class Added { }");
        var type = program.Metadata.Types.First();

        var (finalizers, identities) = (program.Service<IFinalizerResolverFactory>(), program.Service<ITypeIdentityResolverFactory>());
        var (finder, kept, request) = (Finder(program), Kept(type), Request(program));

        Assert.Throws<ArgumentNullException>("finalizers", () => new AddedTypeObstacleFinder(null!, identities));
        Assert.Throws<ArgumentNullException>("identities", () => new AddedTypeObstacleFinder(finalizers, null!));
        Assert.Throws<ArgumentNullException>("type", () => finder.Find(null!, kept, request, program.Services));
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find(type, null!, request, program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(type, kept, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(type, kept, request, null!));
    }
}
