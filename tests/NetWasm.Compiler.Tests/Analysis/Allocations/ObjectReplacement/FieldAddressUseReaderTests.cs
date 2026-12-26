// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class FieldAddressUseReaderTests
{
    private static readonly CliTypeIdentity Inner = CliTypeIdentity.Named(Assembly, "Fixture", "Inner", isValueType: true);
    private static readonly FieldInstanceModel X = Of(Point, PointKey, 5, Int32);
    private static readonly FieldInstanceModel Nested = Of(Point, PointKey, 6, Inner);
    private static readonly FieldInstanceModel Deep = Of(Inner, new(Assembly, 0x02000003), 7, Int64);
    private readonly KeptAddresses _kept = new();

    private static FieldInstanceModel Of(CliTypeIdentity owner, EntityKey key, int token, CliTypeIdentity type) =>
        new(new FieldDefinitionModel(new(Assembly, 0x04000000 + token), key, "F" + token, type.StackKind, false) { SignatureType = type }, owner, type);

    private FieldAddressUseReader Reader() => new(new StackValueConsumerFinder(new StackEffectResolver(new OperandMethodResolver())),
        new AccessedFieldReader(new Fields()), new OperandMethodResolver(), _kept, new FakeTypes());

    // What takes the address of a Point field pushed at 1.
    private int? Read(Func<CilBuilder, CilBuilder> use) =>
        Reader().Read(Facts(Body(use(new CilBuilder().Load(0).Access(CilOperation.LoadFieldAddress, First)).Return())), 1, Point);

    private static CilOperand.TypeIdentity Type(CliTypeIdentity type) => new CilOperand.TypeIdentity(type);

    private static CilOperand.MethodInstance Called(CliTypeIdentity owner, bool isStatic = false, params CliTypeIdentity[] parameters) =>
        new CilOperand.MethodInstance(Method(9, "Run", isStatic, owner, parameters));

    [Fact]
    public void ReadsWritesAndClearsOfTheValueTakeIt()
    {
        Assert.Equal(2, Read(code => code.Access(CilOperation.LoadField, X).Op(CilOperation.Pop)));
        Assert.Equal(3, Read(code => code.Op(CilOperation.LoadInt32, 1).Access(CilOperation.StoreField, X)));
        Assert.Equal(2, Read(code => code.Op(CilOperation.LoadObject, Type(Point)).Op(CilOperation.Pop)));
        Assert.Equal(3, Read(code => code.Load(2).Op(CilOperation.StoreObject, Type(Point))));
        Assert.Equal(2, Read(code => code.Op(CilOperation.InitializeObject, Type(Point))));
    }

    // A field named by its definition is the type's when the definitions agree.
    [Fact]
    public void AFieldNamedByDefinitionIsTheDefiningTypes()
    {
        Assert.Equal(2, Read(code => code.Op(CilOperation.LoadField, new CilOperand.Entity(X.Definition.Key)).Op(CilOperation.Pop)));
        Assert.Null(Read(code => code.Op(CilOperation.LoadField, new CilOperand.Entity(Deep.Definition.Key)).Op(CilOperation.Pop)));
        // A primitive has no fields of its own to compare.
        Assert.Null(Reader().Read(Facts(Body(new CilBuilder().Load(0).Access(CilOperation.LoadFieldAddress, First)
            .Op(CilOperation.LoadField, new CilOperand.Entity(X.Definition.Key)).Op(CilOperation.Pop).Return())), 1, Int32));
    }

    [Fact]
    public void ANestedFieldsAddressIsFollowed()
    {
        Assert.Equal(3, Read(code => code.Access(CilOperation.LoadFieldAddress, Nested).Access(CilOperation.LoadField, Deep).Op(CilOperation.Pop)));
        Assert.Equal(3, Read(code => code.Access(CilOperation.LoadFieldAddress, Nested).Op(CilOperation.Pop)));
        Assert.Null(Read(code => code.Access(CilOperation.LoadFieldAddress, Deep).Op(CilOperation.InitializeObject, Type(Int64))));
    }

    [Fact]
    public void AMethodOfTheStructTakesItUnlessItMayKeepIt()
    {
        CilBuilder Call(CilBuilder code) => code.Op(CilOperation.LoadInt32, 1).Op(CilOperation.Call, Called(Point, false, Int32));

        Assert.Equal(3, Read(Call));

        _kept.Receiver = true;
        Assert.Null(Read(Call));
    }

    public static TheoryData<string> OtherUses() =>
    [
        "another type's method", "static method", "virtual call", "unresolved call", "read as another type", "another type's field",
        "stored", "dup", "volatile", "constrained", "left for the next block",
    ];

    [Theory]
    [MemberData(nameof(OtherUses))]
    public void AnythingElseMayKeepIt(string use) => Assert.Null(Read(code => use switch
    {
        "another type's method" => code.Op(CilOperation.Call, Called(Inner)),
        "static method" => code.Op(CilOperation.Call, Called(Point, true, Int32)),
        "virtual call" => code.Op(CilOperation.CallVirtual, Called(Point)),
        "unresolved call" => code.Op(CilOperation.Call),
        "read as another type" => code.Op(CilOperation.LoadObject, Type(Int64)).Op(CilOperation.Pop),
        "another type's field" => code.Access(CilOperation.LoadField, Deep).Op(CilOperation.Pop),
        "stored" => code.Local(CilOperation.StoreLocal, 2),
        "dup" => code.Op(CilOperation.Duplicate).Op(CilOperation.Pop).Op(CilOperation.Pop),
        "volatile" => code.Op(CilOperation.Volatile).Access(CilOperation.LoadField, X).Op(CilOperation.Pop),
        "constrained" => code.Op(CilOperation.Constrained, Type(Point)).Op(CilOperation.Call, Called(Point)),
        _ => code.Branch(CilOperation.Branch, "next").Label("next").Op(CilOperation.Pop),
    }));

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, 0, Point));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(Facts(Body(new CilBuilder().Return())), 0, null!));
    }

    private sealed class KeptAddresses : ICalleeKeptAddressReader
    {
        public bool Receiver { get; set; }

        public bool Keeps(MethodInstanceModel callee, int argument) => argument == 0 ? Receiver : throw new InvalidOperationException();
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            new[] { X, Nested, Deep }.Single(field => field.Definition.Key == key).Definition;
    }
}
