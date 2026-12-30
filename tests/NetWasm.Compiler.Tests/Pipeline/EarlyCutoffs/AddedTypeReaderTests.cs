// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedTypeReaderTests
{
    private const string Source = "public class A { } public class B { } public class C { } public class D { } public class Has { } public class Unnamed { } public class G<T> { }";

    // Each once, however often and in whichever way the code names it. Of a generic type the items of the methods say whether the program has it.
    [Fact]
    public void ThoseTheProgramHasNoNumberForAreRead()
    {
        using var program = new LoadedFields(Source);
        var identities = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata);
        EntityKey Key(string name) => program.Metadata.Types.Single(type => type.Name == name && type.Key.Assembly.Name == "App").Key;
        CliTypeIdentity Identity(string name) => identities.GetTypeIdentity(Key(name));
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        var first = analysis with { Instructions = analysis.Instructions with { Types = [Key("D"), Key("Has"), program.Metadata.Types.Single(static type => type.GenericArity == 1 && type.Key.Assembly.Name == "App").Key], ConstructedTypes = [Identity("B"), CliTypeIdentity.SzArray(Identity("Unnamed"))] } };
        var second = analysis with { Instructions = analysis.Instructions with { AllocatedTypes = [Identity("A"), Identity("B")], RuntimeTypes = [Identity("C"), Identity("Has")] } };

        var added = program.Service<IAddedTypeReader>().Read([first, second], ProgramNumbers.None with
        {
            Types = ProgramNumbers.None.Types.Add(Identity("Has").CanonicalName, new(7, 7)).Add(identities.GetTypeIdentity(program.Metadata.Types.Single(static type => type.FullName == "System.Object").Key).CanonicalName, new(1, 1)),
        }, Request(program), program.Services);

        Assert.Equal([Identity("A"), Identity("B"), Identity("C"), Identity("D")], added);
    }

    // The code that makes an object names its type alone.
    [Fact]
    public void ABaseTheProgramLacksComesBeforeTheTypesThatDeriveFromIt()
    {
        using var program = new LoadedFields("public class First : Middle { } public class Has { } public class Last : Has { } public class Middle : Last { } public class Second : Middle { } public class G<T> { } public class Third : G<int> { }");
        var identities = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata);
        EntityKey Key(string name) => program.Metadata.Types.Single(type => type.Name == name && type.Key.Assembly.Name == "App").Key;
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        var numbers = program.Metadata.Types.Where(static type => type.Key.Assembly.Name != "App" || type.Name == "Has").Select(type => identities.GetTypeIdentity(type.Key).CanonicalName).Distinct();

        var added = program.Service<IAddedTypeReader>().Read([analysis with { Instructions = analysis.Instructions with { Types = [Key("Third"), Key("Second"), Key("First")] } }],
            ProgramNumbers.None with { Types = ProgramNumbers.None.Types.AddRange(numbers.Select(static name => KeyValuePair.Create(name, new TypeNumber(7, 7)))) }, Request(program), program.Services);

        // So is an instantiation.
        Assert.Equal("Last, Middle, First, Second, G`1, Third", string.Join(", ", added.Select(static type => (type.ElementType ?? type).FullName)));
    }

    // As in a full compile: with what the program asks of its types, and only then.
    [Theory]
    [InlineData("", "Box`1<Item>")]
    [InlineData("RequiresInterfaces", "Box`1<Item>")]
    [InlineData("RequiresTypeFacts", "Box`1<Item>")]
    [InlineData("RequiresTypeFacts, RequiresGenericArguments", "Item, Box`1<Item>")]
    [InlineData("RequiresTypeFacts, RequiresInterfaces", "Box`1<Item>, IBox`1<Item>")]
    [InlineData("RequiresTypeFacts, RequiresGenericDefinitions", "Box`1, Box`1<Item>")]
    public void WhatTheProgramCanAskOfATypeIsReadToo(string facts, string expected)
    {
        using var program = new LoadedFields("public interface IBox<T> { } public class Box<T> : IBox<T> { } public class Item { }");
        var identities = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata);
        CliTypeIdentity Identity(string name) => identities.GetTypeIdentity(program.Metadata.Types.Single(type => type.Name == name && type.Key.Assembly.Name == "App").Key);
        var box = CliTypeIdentity.GenericInstantiation(Identity("Box`1"), [Identity("Item")]);
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        var named = analysis with { Instructions = analysis.Instructions with { ConstructedTypes = [box, CliTypeIdentity.SzArray(box), CliTypeIdentity.GenericInstantiation(Identity("Box`1"), [CliTypeIdentity.GenericParameter(method: false, 0)])] } };
        var numbers = ProgramNumbers.None.Types.Add(identities.GetTypeIdentity(program.Metadata.Types.Single(static type => type.FullName == "System.Object").Key).CanonicalName, new(1, 1));

        var added = program.Service<IAddedTypeReader>().Read([named], ProgramNumbers.None with { Types = numbers }, Request(program, facts.Split(", ")), program.Services);

        Assert.Equal(expected, string.Join(", ", added.Select(static type => type.Shape == CliTypeShape.Named ? type.FullName : $"{type.ElementType!.FullName}<{string.Join(", ", type.TypeArguments.Select(static argument => argument.FullName))}>")));
    }

    // A constructor that makes a value, and a call with the struct as its receiver, name only its fields. One that the program has, and
    // of which it has no object, has no number either.
    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadFieldAddress)]
    [InlineData(CilOperation.StoreField)]
    public void AStructOfWhichOnlyTheFieldsAreNamedIsReadToo(CilOperation operation)
    {
        using var program = new LoadedFields("public struct Pair { public int First; public static int Shared; } public struct Had { public int Old; } public struct Each<T> { public T One, Other; } public class Item { public int Side; }");
        var identities = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata);
        CliTypeIdentity Identity(string name) => identities.GetTypeIdentity(program.Metadata.Types.Single(type => type.Name == name && type.Key.Assembly.Name == "App").Key);
        ReachabilityEntityReference Named(CilOperation used, string name) => new(used, program.Field(name).Key);
        var number = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        FieldInstanceModel Of(string name) => new(program.Field(name), CliTypeIdentity.GenericInstantiation(Identity("Each`1"), [name == "One" ? number : CliTypeIdentity.FromStackKind(CliValueKind.I8)]), number);
        var (hasher, analysis) = (new ProgramItemHasher(), EditedMethodFixtures.Analysis(Method(0x06000001)));
        var numbers = ProgramNumbers.None with { Types = ProgramNumbers.None.Types.Add(identities.GetTypeIdentity(program.Metadata.Types.Single(static type => type.FullName == "System.ValueType").Key).CanonicalName, new(1, 1)) };
        var request = Request(program) with
        {
            Inputs = Units.EarlyCutoffFixtures.Observation(CompilationInputs.Empty with
            {
                Items = new[] { hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(Named(operation, "Old"))), hasher.Hash(ProgramItemKinds.Fields, Of("Other").CanonicalName) }.ToFrozenSet(),
            }, CompilationInputs.Empty),
        };

        var used = analysis with
        {
            Instructions = analysis.Instructions with
            {
                // The field of a type is there without an object of it.
                Fields = [Of("One"), Of("Other"), new(program.Field("Shared"), CliTypeIdentity.GenericInstantiation(Identity("Each`1"), [CliTypeIdentity.FromStackKind(CliValueKind.F8)]), number)],
                Entities = [Named(CilOperation.LoadStaticField, "Shared"), Named(operation, "Old"), Named(operation, "Side")],
            },
        };
        Assert.Equal([Of("One").DeclaringType], program.Service<IAddedTypeReader>().Read([used], numbers, request, program.Services));
        used = analysis with { Instructions = analysis.Instructions with { Entities = [Named(operation, "First")] } };
        Assert.Equal([Identity("Pair")], program.Service<IAddedTypeReader>().Read([used], numbers, request, program.Services));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);
        var reader = program.Service<IAddedTypeReader>();
        var (identities, bases, facts, closures) = (program.Service<ITypeIdentityResolverFactory>(), program.Service<IMetadataIdentityBaseTypeResolverFactory>(),
            program.Service<IRuntimeTypeTableFactReader>(), program.Service<IRuntimeTypeFactsClosurePlannerFactory>());
        var hasher = new ProgramItemHasher();

        Assert.Throws<ArgumentNullException>("identities", () => new AddedTypeReader(null!, bases, facts, closures, hasher));
        Assert.Throws<ArgumentNullException>("bases", () => new AddedTypeReader(identities, null!, facts, closures, hasher));
        Assert.Throws<ArgumentNullException>("facts", () => new AddedTypeReader(identities, bases, null!, closures, hasher));
        Assert.Throws<ArgumentNullException>("closures", () => new AddedTypeReader(identities, bases, facts, null!, hasher));
        Assert.Throws<ArgumentNullException>("hasher", () => new AddedTypeReader(identities, bases, facts, closures, null!));
        Assert.Throws<ArgumentNullException>("methods", () => reader.Read(null!, ProgramNumbers.None, Request(program), program.Services));
        Assert.Throws<ArgumentNullException>("numbers", () => reader.Read([], null!, Request(program), program.Services));
        Assert.Throws<ArgumentNullException>("request", () => reader.Read([], ProgramNumbers.None, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read([], ProgramNumbers.None, Request(program), null!));
    }

    private static EarlyCutoffRequest Request(LoadedFields program, params string[] facts) => RoundFixtures.Request() with
    {
        Metadata = program.Metadata,
        Inputs = Units.EarlyCutoffFixtures.Observation(CompilationInputs.Empty with { Items = facts.Select(fact => new ProgramItemHasher().Hash(ProgramItemKinds.Facts, fact)).ToFrozenSet() }, CompilationInputs.Empty),
    };
}
