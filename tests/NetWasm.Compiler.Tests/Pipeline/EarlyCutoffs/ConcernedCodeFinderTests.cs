// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ConcernedCodeFinderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        namespace App
        {
            public interface IShape { int Sides(); }
            public interface IOther { int Sides(); }
            public sealed class Square : IShape { public int Sides() => 4; }
            public sealed class Started { public static int Value; static Started() => Value = 1; }
            public struct Pair { public int First; }
            public ref struct Passing { public int First; }
            public enum Kind { One }
            public abstract class Part : IShape { public int Sides() => 5; }
            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] public sealed class Laid { public int First; }
            public static class EntryPoint
            {
                public static int Calls() => 1;
                public static int Shares() => 2;
                public static T Lists<T>(T value) => value;
            }
        }
        """);

    public void Dispose() => _program.Dispose();

    // The code whose virtual method the types answer, and the code that lists types of their kind.
    [Fact]
    public void TheCodeWithACaseForAnAddedTypeIsFound()
    {
        var (shape, other) = (Method("Sides", "IShape"), Method("Sides", "IOther"));
        var (calls, lists) = (Method("Calls"), Instantiation("Lists"));
        ImmutableArray<UnitTypeCases> cases =
        [
            new(UnitTypeCaseReason.SharedVirtualCall, UnitDeclarationCodec.Of(shape), []), new(UnitTypeCaseReason.VirtualCall, UnitDeclarationCodec.Of(shape), [new(calls.Definition.Key, [])]),
            new(UnitTypeCaseReason.VirtualCall, UnitDeclarationCodec.Of(other), [new(Method("Shares").Definition.Key, [])]),
            new(UnitTypeCaseReason.UninitializedObjects, null, [Encode(lists), new(calls.Definition.Key, [])]),
            new(UnitTypeCaseReason.StaticConstructors, null, [new(Method("Shares").Definition.Key, [])]),
        ];

        var square = Find(cases, "Square");
        Assert.Equal([CompiledMethodKey.Of(calls), CompiledMethodKey.Of(lists)], square.Methods.Select(static method => method.Key));
        Assert.Equal([shape], square.Shared);
        Assert.Equal([shape, shape], square.Answers.Select(static answer => answer.Declaration));

        var started = Find(cases, "Started");
        Assert.Equal([lists.Definition.Key, calls.Definition.Key, Method("Shares").Definition.Key], started.Methods.Select(static method => method.Definition));
        Assert.Empty(started.Shared);
        Assert.Empty(Find(cases).Methods);
        Assert.Equal([Type("Started")], started.Receivers);

        // Any struct can be boxed later. No object is of an abstract class or a ref struct, and a box of a nullable is one of its value.
        var pair = Find(cases, "Pair", "Part", "Passing", "Kind");
        Assert.Equal([lists.Definition.Key, calls.Definition.Key], pair.Methods.Select(static method => method.Definition));
        Assert.Equal([Type("Pair"), Type("Kind")], pair.Receivers);
        var nullable = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "Nullable`1", true), [Type("Pair")]);
        Assert.True(Finder().Find(cases, [nullable], ChangedOverrides.None, new Answers(), RoundFixtures.Request(), _program.Services).Holds(out var code, out _));
        Assert.Empty(code!.Receivers);
        // An array has virtual methods to answer, and is in no list: it is made by its length and has no static constructor.
        CliTypeIdentity[] arrays = [CliTypeIdentity.SzArray(Type("Pair")), CliTypeIdentity.Array(Type("Square"), 2)];
        Assert.True(Finder().Find(cases, [.. arrays, CliTypeIdentity.SzArray(CliTypeIdentity.GenericParameter(method: false, 0))], ChangedOverrides.None, new Answers(), RoundFixtures.Request(), _program.Services)
            .Holds(out var made, out _));
        Assert.Equal(arrays, made!.Receivers);
        Assert.Empty(made.Methods);
        // One with a type parameter in it has no objects, nor has a pointer.
        var open = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "ValueTuple`1", true), [CliTypeIdentity.GenericParameter(method: false, 0)]);
        Assert.True(Finder().Find(cases, [open, CliTypeIdentity.UnmanagedPointer(Type("Pair"))], ChangedOverrides.None, new Answers(), RoundFixtures.Request(), _program.Services).Holds(out var none, out _));
        Assert.Empty(none!.Receivers);
    }

    // Lists of types stay as they are, and so do the calls of a method that no edit gave a class.
    [Theory]
    [InlineData("Sides", true)]
    [InlineData("Corners", false)]
    public void TheCodeThatPicksAnOverrideIsFound(string name, bool isConcerned)
    {
        var (shape, calls) = (Method("Sides", "IShape"), Method("Calls"));
        ImmutableArray<UnitTypeCases> cases = [new(UnitTypeCaseReason.SharedVirtualCall, UnitDeclarationCodec.Of(shape), []), new(UnitTypeCaseReason.VirtualCall, UnitDeclarationCodec.Of(shape), [new(calls.Definition.Key, [])]),
            new(UnitTypeCaseReason.UninitializedObjects, null, [Encode(Instantiation("Lists"))])];

        Assert.True(Finder().Find(cases, [], new(new HashSet<string> { name }, [Type("Square")]), new Answers(), RoundFixtures.Request() with { Metadata = _program.Metadata }, _program.Services).Holds(out var code, out _));

        Assert.Equal(isConcerned ? [calls.Definition.Key] : [], code.Methods.Select(static method => method.Definition));
        Assert.Equal(isConcerned ? [shape] : [], code.Shared);
        Assert.Empty(code.Receivers);
    }

    // Nothing calls it, and the program's function for it stays as it is.
    [Fact]
    public void AVirtualMethodThatAnEditTookAwayHasNoCases()
    {
        var taken = UnitDeclarationCodec.Of(Method("Sides", "IShape")) with { Definition = new(Key("IShape").Assembly, 0x06000FFF) };

        Assert.True(Finder().Find([new(UnitTypeCaseReason.SharedVirtualCall, taken, [])], [Type("Square")], ChangedOverrides.None, new Answers(),
            RoundFixtures.Request() with { Metadata = _program.Metadata }, _program.Services).Holds(out var code, out _));

        Assert.Empty(code.Shared);
    }

    // The page may still run it, as it was. There is nothing to compile it from.
    [Fact]
    public void CodeThatAnEditTookAwayGetsNoCase()
    {
        var (shape, calls, lists) = (Method("Sides", "IShape"), Method("Calls"), Encode(Instantiation("Lists")));
        var taken = new EntityKey(calls.Definition.Key.Assembly, 0x06000FFF);
        // Another assembly has a method by the number.
        var elsewhere = new EntityKey(new("Elsewhere"), calls.Definition.Key.MetadataToken);

        var code = Find([new(UnitTypeCaseReason.VirtualCall, UnitDeclarationCodec.Of(shape), [new(taken, []), new(elsewhere, []), new(taken, lists.Encoding), new(calls.Definition.Key, [])])], "Square");

        Assert.Equal([calls.Definition.Key], code.Methods.Select(static method => method.Definition));
    }

    // Its class may come back, and then the calls are there again.
    [Fact]
    public void AVirtualMethodThatWentWithItsClassIsAnObstacle()
    {
        var shape = UnitDeclarationCodec.Of(Method("Sides", "IShape"));
        var lost = shape with { DeclaringType = CliTypeIdentity.Named(Key("IShape").Assembly, "App", "Lost", isValueType: false), Definition = new(Key("IShape").Assembly, 0x06000FFF) };

        Assert.False(Finder().Find([new(UnitTypeCaseReason.SharedVirtualCall, lost, [])], [Type("Square")], ChangedOverrides.None, new Answers(),
            RoundFixtures.Request("App") with { Metadata = _program.Metadata }, _program.Services).Holds(out _, out var obstacle));

        Assert.Equal("App.Lost is gone", obstacle);
    }

    [Fact]
    public void ANameThatIsGoneIsAnObstacle()
    {
        Assert.Equal("Sides is gone", Blocked(new(UnitTypeCaseReason.SharedVirtualCall, UnitDeclarationCodec.Of(Method("Sides", "IShape")), []), "Sides"));
        Assert.Equal("the marshalling of structs lists those it can marshal", Blocked(new(UnitTypeCaseReason.StructMarshalling, null, [new(Method("Calls").Definition.Key, [])]), "", "Laid"));
        Assert.Equal("Lists is gone", Blocked(new(UnitTypeCaseReason.UninitializedObjects, null, [Encode(Instantiation("Lists"))]), "Lists"));
    }

    // The code that calls the method has it in place, and its cases can be written.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AComparisonThatCallsShareAFunctionForIsAnObstacle(bool isShared)
    {
        var shape = Method("Sides", "IShape");
        var comparison = _program.Metadata.Methods.Single(method => method.Name == "Equals" && _program.Services.Types.GetTypeDefinition(method.DeclaringType).FullName == "System.ValueType");
        var target = new MethodInstanceModel(comparison, CliTypeIdentity.FromDefinition(_program.Services.Types.GetTypeDefinition(comparison.DeclaringType)), [], comparison.Signature);
        UnitTypeCases held = isShared ? new(UnitTypeCaseReason.SharedVirtualCall, UnitDeclarationCodec.Of(shape), [])
            : new(UnitTypeCaseReason.VirtualCall, UnitDeclarationCodec.Of(shape), [new(Method("Calls").Definition.Key, [])]);
        var request = RoundFixtures.Request() with { Metadata = _program.Metadata };

        var found = Finder().Find([held], [Type("Square")], ChangedOverrides.None, new Answers(target), request, _program.Services);

        Assert.Equal(!isShared, found.Holds(out _, out var obstacle));
        Assert.Equal(isShared ? $"{target.CanonicalName} answers for {Type("Square")}, and the program's calls share a function that has no place for it" : null, obstacle);
        Assert.True(Finder().Find([held], [Type("Square")], ChangedOverrides.None, new Answers(shape), request, _program.Services).Holds(out _, out _));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = Finder();
        var (answers, request) = (new Answers(), RoundFixtures.Request());

        Assert.Throws<ArgumentNullException>("removed", () => new ConcernedCodeFinder(null!, new HeldDeclarations(null), new HeldCodeReader(new Held(null)), new NullableTypeResolver(), []));
        Assert.Throws<ArgumentNullException>("held", () => new ConcernedCodeFinder(new RemovedTypeFinderFactory(), new HeldDeclarations(null), null!, new NullableTypeResolver(), []));
        Assert.Throws<ArgumentNullException>("declarations", () => new ConcernedCodeFinder(new RemovedTypeFinderFactory(), null!, new HeldCodeReader(new Held(null)), new NullableTypeResolver(), []));
        Assert.Throws<ArgumentNullException>("lists", () => new ConcernedCodeFinder(new RemovedTypeFinderFactory(), new HeldDeclarations(null), new HeldCodeReader(new Held(null)), new NullableTypeResolver(), null!));
        Assert.Throws<ArgumentNullException>("nullables", () => new ConcernedCodeFinder(new RemovedTypeFinderFactory(), new HeldDeclarations(null), new HeldCodeReader(new Held(null)), null!, []));
        Assert.Throws<ArgumentNullException>("added", () => finder.Find([], null!, ChangedOverrides.None, answers, request, _program.Services));
        Assert.Throws<ArgumentNullException>("overrides", () => finder.Find([], [], null!, answers, request, _program.Services));
        Assert.Throws<ArgumentNullException>("answered", () => finder.Find([], [], ChangedOverrides.None, null!, request, _program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find([], [], ChangedOverrides.None, answers, null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find([], [], ChangedOverrides.None, answers, request, null!));
    }

    private static ConcernedCodeFinder Finder(string? gone = null) => new(new RemovedTypeFinderFactory(), new HeldDeclarations(gone), new HeldCodeReader(new Held(gone)), new NullableTypeResolver(),
        [new UninitializedObjectRule(new NullableTypeResolver()), new StaticConstructorRule(), new StructMarshallingRule()]);

    private ConcernedCode Find(ImmutableArray<UnitTypeCases> cases, params string[] added)
    {
        Assert.True(Finder().Find(cases, [.. added.Select(Type)], ChangedOverrides.None, new Answers(), RoundFixtures.Request() with { Metadata = _program.Metadata }, _program.Services).Holds(out var code, out _));
        return code!;
    }

    private string? Blocked(UnitTypeCases cases, string gone, string added = "Square")
    {
        Assert.False(Finder(gone).Find([cases], [Type(added)], ChangedOverrides.None, new Answers(), RoundFixtures.Request() with { Metadata = _program.Metadata }, _program.Services).Holds(out _, out var obstacle));
        return obstacle;
    }

    private static UnitMethodInstance Encode(MethodInstanceModel method) => UnitMethodInstanceCodec.Encode(method);

    private CliTypeIdentity Type(string name) => CliTypeIdentity.FromDefinition(_program.Services.Types.GetTypeDefinition(Key(name)));

    private EntityKey Key(string name) => _program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name).Key;

    private MethodInstanceModel Method(string name, string type = "EntryPoint")
    {
        var definition = _program.Metadata.Methods.Single(method => method.Key.Assembly.Name == "App" && method.Name == name && _program.Services.Types.GetTypeDefinition(method.DeclaringType).Name == type);
        return new(definition, Type(type), [], definition.Signature);
    }

    private MethodInstanceModel Instantiation(string name) => Method(name) with { MethodArguments = [CliTypeIdentity.Primitive("System.Int32", CliValueKind.I4)] };

    // Reads what is there.
    private sealed class HeldDeclarations(string? gone) : IHeldDeclarationReader
    {
        public CutoffFinding<MethodInstanceModel> Read(UnitDeclaration held, IRemovedTypeFinder removed, MetadataCompilationSnapshot program, ProgramMetadataServices metadata) =>
            removed.Find(held.DeclaringType) is { } type ? CutoffFinding<MethodInstanceModel>.Blocked($"{type.FullName} is gone")
            : metadata.Methods.GetMethod(held.Definition) is var method && method.Name == gone
                ? CutoffFinding<MethodInstanceModel>.Blocked($"{gone} is gone")
                : new MethodInstanceModel(method, held.DeclaringType, held.MethodArguments, held.Signature);
    }

    private sealed class Held(string? gone) : IHeldMethodReader
    {
        public CutoffFinding<MethodInstanceModel> Read(UnitMethodInstance held, IRemovedTypeFinder removed, MetadataCompilationSnapshot program, ProgramMetadataServices metadata) =>
            UnitMethodInstanceCodec.Decode(held, metadata.Methods, metadata.Fields) is var method && method.Definition.Name == gone
                ? CutoffFinding<MethodInstanceModel>.Blocked($"{gone} is gone")
                : method;
    }

    // Square is a shape, and nothing else answers anything.
    private sealed class Answers(MethodInstanceModel? target = null) : IAnsweredDeclarationFinder
    {
        public ImmutableArray<AnsweredDeclaration> Find(IReadOnlyCollection<MethodInstanceModel> declarations, IReadOnlyCollection<CliTypeIdentity> types) =>
            [.. declarations.Where(declaration => declaration.DeclaringType.FullName == "App.IShape" && types.Any(static type => type.FullName == "App.Square"))
                .Select(declaration => new AnsweredDeclaration(declaration, target is null ? [] : [new(types.First(), target)]))];
    }
}
