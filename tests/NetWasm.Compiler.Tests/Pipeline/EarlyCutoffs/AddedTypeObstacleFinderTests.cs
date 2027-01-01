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
    [InlineData("interface Added { }", null)]
    [InlineData("interface Added<T> { }", "is a generic type, which the program can ask for")]
    [InlineData("enum Added { One }", null)]
    [InlineData("delegate void Added();", null)]
    [InlineData("ref struct Added { ref int number; }", null)]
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

        var found = Finder(program).Find(Identity(program, type), Kept(type), Request(program), program.Services);

        Assert.Equal(reason is null ? null : $"{Identity(program, type)} is new and {reason}", found);
    }

    // The closed ones of it are no obstacle.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOpenInstantiationIsAnObstacle(bool isOpen)
    {
        using var program = new LoadedFields("public class Added<T> { }");
        var definition = program.Metadata.Types.Single(static type => type.Key.Assembly.Name == "App" && type.Name.StartsWith("Added", StringComparison.Ordinal));
        var type = CliTypeIdentity.GenericInstantiation(Identity(program, definition), [isOpen ? CliTypeIdentity.GenericParameter(method: false, 0) : CliTypeIdentity.FromStackKind(CliValueKind.I4)]);

        Assert.Equal(isOpen, Finder(program).Find(type, Kept(definition), Request(program), program.Services) is not null);
    }

    // Its module initializer has not run, for one.
    [Fact]
    public void ATypeOfAnAssemblyTheProgramHasNoCodeOfIsAnObstacle()
    {
        using var program = new LoadedFields("public class Added { }");
        var type = program.Metadata.Types.Single(static type => type.Key.Assembly.Name == "App" && type.Name == "Added");

        Assert.EndsWith("is new and is the first use of its assembly", Finder(program).Find(Identity(program, type), RoundFixtures.Kept(EditedMethodFixtures.Program()), Request(program), program.Services),
            StringComparison.Ordinal);
    }

    // What an instantiation's own definition says counts. An array has none, and its element is looked at by itself.
    [Theory]
    [InlineData("Plain", null)]
    [InlineData("IPlain", null)]
    [InlineData("Counted", null)]
    [InlineData("Started", null)]
    [InlineData("Constant", null)]
    [InlineData("Closed", "has a finalizer")]
    [InlineData("Asked", null)]
    [InlineData("Array", null)]
    [InlineData("Table", null)]
    [InlineData("Pointer", "is a primitive type or a pointer")]
    [InlineData("System.Collections.Generic.IEnumerable`1", null)]
    public void AnInstantiationHasMoreObstacles(string name, string? reason)
    {
        using var program = new LoadedFields("""
            public class Plain<T> { public T Value; } public interface IPlain<T> { } public class Counted<T> { public static int Count; } public class Started<T> { static Started() { } }
            public class Constant<T> { public const int One = 1; } public class Closed<T> { ~Closed() { } } public delegate void Asked<T>();
            """);
        var argument = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var definition = program.Metadata.Types.FirstOrDefault(type => type.FullName == name || type.FullName == name + "`1");
        var type = name switch
        {
            "Array" => CliTypeIdentity.SzArray(argument),
            "Table" => CliTypeIdentity.Array(argument, 2),
            "Pointer" => CliTypeIdentity.UnmanagedPointer(argument),
            _ => CliTypeIdentity.GenericInstantiation(Identity(program, definition!), [argument]),
        };
        var kept = RoundFixtures.Kept(EditedMethodFixtures.Program() with { DirectMethods = program.Metadata.Assemblies.ToDictionary(static assembly => new EntityKey(assembly.Identity, 0x06000001), static _ => "") });

        Assert.Equal(reason is null ? null : $"{type} is new and {reason}", Finder(program).Find(type, kept, Request(program), program.Services));
    }

    private static CliTypeIdentity Identity(LoadedFields program, TypeDefinitionModel type) => program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata).GetTypeIdentity(type.Key);

    // A program that has a method of the assembly.
    private static KeptCompilation Kept(TypeDefinitionModel type) => RoundFixtures.Kept(EditedMethodFixtures.Program() with
    {
        DirectMethods = new Dictionary<EntityKey, string> { [new(type.Key.Assembly, 0x06000001)] = "" },
    });

    private static EarlyCutoffRequest Request(LoadedFields program) => RoundFixtures.Request() with { Metadata = program.Metadata };

    private static AddedTypeObstacleFinder Finder(LoadedFields program) =>
        new(program.Service<IFinalizerResolverFactory>());

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields("public class Added { }");
        var type = program.Metadata.Types.First();

        var (finder, kept, request) = (Finder(program), Kept(type), Request(program));

        Assert.Throws<ArgumentNullException>("finalizers", () => new AddedTypeObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("type", () => finder.Find(null!, kept, request, program.Services));
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find(Identity(program, type), null!, request, program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(Identity(program, type), kept, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Identity(program, type), kept, request, null!));
    }
}
