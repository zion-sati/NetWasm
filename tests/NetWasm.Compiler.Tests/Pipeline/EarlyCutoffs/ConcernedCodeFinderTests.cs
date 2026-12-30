// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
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

        // No object is of an abstract class, and an edit that makes one of a struct is compiled whole.
        Assert.Empty(Find(cases, "Pair", "Part").Methods);
        Assert.Empty(Find(cases, "Pair", "Part").Receivers);
    }

    [Fact]
    public void ANameThatIsGoneIsAnObstacle()
    {
        Assert.Equal("Sides is gone", Blocked(new(UnitTypeCaseReason.SharedVirtualCall, UnitDeclarationCodec.Of(Method("Sides", "IShape")), []), "Sides"));
        Assert.Equal("the marshalling of structs lists those it can marshal", Blocked(new(UnitTypeCaseReason.StructMarshalling, null, [new(Method("Calls").Definition.Key, [])]), "", "Laid"));
        Assert.Equal("Lists is gone", Blocked(new(UnitTypeCaseReason.UninitializedObjects, null, [Encode(Instantiation("Lists"))]), "Lists"));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = Finder();
        var (answers, request) = (new Answers(), RoundFixtures.Request());

        Assert.Throws<ArgumentNullException>("removed", () => new ConcernedCodeFinder(null!, new HeldDeclarations(null), new Held(null), []));
        Assert.Throws<ArgumentNullException>("held", () => new ConcernedCodeFinder(new RemovedTypeFinderFactory(), new HeldDeclarations(null), null!, []));
        Assert.Throws<ArgumentNullException>("declarations", () => new ConcernedCodeFinder(new RemovedTypeFinderFactory(), null!, new Held(null), []));
        Assert.Throws<ArgumentNullException>("lists", () => new ConcernedCodeFinder(new RemovedTypeFinderFactory(), new HeldDeclarations(null), new Held(null), null!));
        Assert.Throws<ArgumentNullException>("added", () => finder.Find([], null!, answers, request, _program.Services));
        Assert.Throws<ArgumentNullException>("answered", () => finder.Find([], [], null!, request, _program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find([], [], answers, null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find([], [], answers, request, null!));
    }

    private static ConcernedCodeFinder Finder(string? gone = null) => new(new RemovedTypeFinderFactory(), new HeldDeclarations(gone), new Held(gone),
        [new UninitializedObjectRule(), new StaticConstructorRule(), new StructMarshallingRule()]);

    private ConcernedCode Find(ImmutableArray<UnitTypeCases> cases, params string[] added)
    {
        Assert.True(Finder().Find(cases, [.. added.Select(Type)], new Answers(), RoundFixtures.Request(), _program.Services).Holds(out var code, out _));
        return code!;
    }

    private string? Blocked(UnitTypeCases cases, string gone, string added = "Square")
    {
        Assert.False(Finder(gone).Find([cases], [Type(added)], new Answers(), RoundFixtures.Request(), _program.Services).Holds(out _, out var obstacle));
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
            metadata.Methods.GetMethod(held.Definition) is var method && method.Name == gone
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
    private sealed class Answers : IAnsweredDeclarationFinder
    {
        public ImmutableArray<AnsweredDeclaration> Find(IReadOnlyCollection<MethodInstanceModel> declarations, IReadOnlyCollection<CliTypeIdentity> types) =>
            [.. declarations.Where(declaration => declaration.DeclaringType.FullName == "App.IShape" && types.Any(static type => type.FullName == "App.Square"))
                .Select(static declaration => new AnsweredDeclaration(declaration, []))];
    }
}
