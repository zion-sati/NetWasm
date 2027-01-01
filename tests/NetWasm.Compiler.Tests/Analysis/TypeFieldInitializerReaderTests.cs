// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis;

// The types that a class's read-only fields of type Type start with: what the methods that ask for their attributes have in their code.
public sealed class TypeFieldInitializerReaderTests
{
    private static readonly EntityKey Shown = new(Assembly, 0x04000001);
    private static readonly EntityKey Other = new(Assembly, 0x04000002);
    private static readonly string Held = Method("Fixture.Held", ".ctor", 1).DeclaringType.CanonicalName;

    [Fact]
    public void GivesTheTypeThatAConstructorStartsByStoring()
    {
        Assert.Equal([$"{Held} {Shown}={Named("Old").CanonicalName}"], Constructor([.. Initializer("Old")]));
        // A debug build may put a nop anywhere.
        Assert.Equal([$"{Held} {Shown}={Named("Old").CanonicalName}"], Constructor([Plain(CilOperation.Nop), .. Initializer("Old"), Plain(CilOperation.Nop)]));
        // Another field's store after it is no obstacle, and reading the field is none.
        Assert.Equal([$"{Held} {Shown}={Named("Old").CanonicalName}"],
            Constructor([.. Initializer("Old"), Of(CilOperation.StoreField, Other), Of(CilOperation.LoadField, Shown)]));
    }

    [Fact]
    public void AConstructorThatDoesAnythingElseWithTheFieldGivesNoType()
    {
        CilInstruction[][] bodies =
        [
            [],
            // Stores a value it is given.
            [Plain(CilOperation.LoadArgument), Plain(CilOperation.LoadArgument), Of(CilOperation.StoreField, Shown)],
            [Plain(CilOperation.LoadArgument), Plain(CilOperation.LoadNull), Plain(CilOperation.MaterializeType), Of(CilOperation.StoreField, Shown)],
            [.. Initializer("Old")[..2], Plain(CilOperation.LoadNull), Of(CilOperation.StoreField, Shown)],
            // Stores the type elsewhere, or only reads the field.
            [.. Initializer("Old")[..3], Of(CilOperation.StoreField, Other)],
            [.. Initializer("Old")[..3], Of(CilOperation.LoadField, Shown)],
            // Writes it again, or lets another do so.
            [.. Initializer("Old"), Of(CilOperation.StoreField, Shown)],
            [.. Initializer("Old"), Of(CilOperation.LoadFieldAddress, Shown)],
        ];

        Assert.All(bodies, static body => Assert.Equal([$"{Held} {Shown}=?"], Constructor(body)));
    }

    [Fact]
    public void EachFieldOfTheClassHasAnItem() =>
        Assert.Equal([$"{Held} {Shown}={Named("Old").CanonicalName}", $"{Held} {Other}=?"],
            Read(".ctor", isStatic: false, [.. Initializer("Old")], Field(Shown), Field(Other)));

    // Each constructed class of a generic one has constructors, which may give the field different types.
    [Fact]
    public void AnItemNamesTheConstructedClass()
    {
        var one = Read(Method("Fixture.Held<A>", ".ctor", 1), isStatic: false, [.. Initializer("Old")], Field(Shown));
        var other = Read(Method("Fixture.Held<B>", ".ctor", 1), isStatic: false, [.. Initializer("Old")], Field(Shown));

        Assert.Empty(one.Intersect(other));
    }

    [Fact]
    public void AnotherMethodThatMayWriteTheFieldSaysSoOnce()
    {
        CilInstruction[] writes = [Of(CilOperation.LoadFieldAddress, Shown), Of(CilOperation.StoreField, Shown), Of(CilOperation.LoadField, Shown)];

        Assert.Equal([$"{Held} {Shown}=?"], Read("Change", isStatic: false, writes, Field(Shown)));
        Assert.Equal([$"{Held} {Shown}=?"], Read(".ctor", isStatic: true, writes, Field(Shown)));
        Assert.Empty(Read("Show", isStatic: false, [Of(CilOperation.LoadField, Shown)], Field(Shown)));
    }

    // Only the value of a private, read-only field of an object is told without the program running.
    [Fact]
    public void OtherFieldsHaveNoItem()
    {
        FieldDefinitionModel[] others =
        [
            Field(Shown) with { IsPrivate = false }, Field(Shown) with { IsInitOnly = false }, Field(Shown) with { IsStatic = true },
            Field(Shown) with { SignatureType = Named("Type") },
        ];

        Assert.All(others, static field =>
        {
            Assert.Empty(Read(".ctor", isStatic: false, [.. Initializer("Old")], field));
            Assert.Empty(Read("Change", isStatic: false, [Of(CilOperation.StoreField, Shown)], field));
        });
    }

    [Fact]
    public void RejectsWhatItNeedsAndIsNotGiven()
    {
        var definitions = new UnaskedDefinitions();

        Assert.Throws<ArgumentNullException>("types", () => new TypeFieldInitializerReader(null!, definitions, new HeldTypeFieldClassifier()));
        Assert.Throws<ArgumentNullException>("fields", () => new TypeFieldInitializerReader(definitions, null!, new HeldTypeFieldClassifier()));
        Assert.Throws<ArgumentNullException>("held", () => new TypeFieldInitializerReader(definitions, definitions, null!));
        Assert.Throws<ArgumentNullException>("field", () => new HeldTypeFieldClassifier().Classify(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => new TypeFieldInitializerReader(definitions, definitions, new HeldTypeFieldClassifier()).Read(null!));
    }

    private static string[] Constructor(CilInstruction[] body) => Read(".ctor", isStatic: false, body, Field(Shown));

    private static string[] Read(string name, bool isStatic, CilInstruction[] body, params FieldDefinitionModel[] fields) =>
        Read(Method("Fixture.Held", name, 1), isStatic, body, fields);

    private static string[] Read(MethodInstanceModel method, bool isStatic, CilInstruction[] body, params FieldDefinitionModel[] fields)
    {
        method = method with { Definition = method.Definition with { IsStatic = isStatic } };
        var definitions = new Definitions(fields);
        return [.. new TypeFieldInitializerReader(definitions, definitions, new HeldTypeFieldClassifier()).Read(MethodAnalysis(method) with
        {
            Body = Managed(method, new CilMethodBody(method.Definition, 1, [],
                [.. body.Append(Plain(CilOperation.Return)).Select(static (instruction, index) => Instruction(index, instruction.Operation, instruction.Operand))])),
        })];
    }

    // ldarg.0; ldtoken; GetTypeFromHandle, as the compiler has it; stfld
    private static CilInstruction[] Initializer(string type) =>
    [
        Plain(CilOperation.LoadArgument), Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Named(type))),
        Plain(CilOperation.MaterializeType), Of(CilOperation.StoreField, Shown),
    ];

    private static CilInstruction Plain(CilOperation operation) => Instruction(0, operation, new CilOperand.None());

    private static CilInstruction Of(CilOperation operation, EntityKey field) => Instruction(0, operation, new CilOperand.Entity(field));

    private static FieldDefinitionModel Field(EntityKey key) => new(key, new(Assembly, 0x02000001), "_shown", CliValueKind.ManagedReference, false)
    {
        IsPrivate = true,
        IsInitOnly = true,
        SignatureType = CliTypeIdentity.Named(Assembly, "System", "Type", false),
    };

    private sealed class Definitions(FieldDefinitionModel[] fields) : ITypeRepository, IFieldRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Fixture", "Held", false, [.. fields.Select(static field => field.Key)], []);

        public FieldDefinitionModel GetField(EntityKey key) =>
            fields.SingleOrDefault(field => field.Key == key) ?? Field(key) with { IsPrivate = false };
    }
}
