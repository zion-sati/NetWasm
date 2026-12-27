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
    private readonly Calls _calls = new();

    private static FieldInstanceModel Of(CliTypeIdentity owner, EntityKey key, int token, CliTypeIdentity type) =>
        new(new FieldDefinitionModel(new(Assembly, 0x04000000 + token), key, "F" + token, type.StackKind, false) { SignatureType = type }, owner, type);

    private FieldAddressUseReader Reader() => new(new StackValueTakerFinder(new StackEffectResolver(new OperandMethodResolver())),
        new AccessedFieldReader(new Fields()),
        new PartAccessDecider(new AccessedFieldReader(new Fields()), new FakeTypes(), new OperandMethodResolver(), new ArgumentTypeReader()), _calls);

    // What takes the address of a Point field pushed at 1.
    private int? Read(Func<CilBuilder, CilBuilder> use) =>
        Reader().Read(Facts(Body(use(new CilBuilder().Load(0).Access(CilOperation.LoadFieldAddress, First)).Return())), 1, Point);

    private static CilOperand.TypeIdentity Type(CliTypeIdentity type) => new CilOperand.TypeIdentity(type);

    private static CilOperand.MethodInstance Called(CliTypeIdentity owner, params CliTypeIdentity[] parameters) =>
        new(Method(9, "Run", isStatic: false, owner, parameters));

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

    // As its receiver, also a nested field's method's, or as an argument by reference.
    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void ACallThatBorrowsItTakesIt(CilOperation operation)
    {
        CilBuilder Own(CilBuilder code) => code.Op(CilOperation.LoadInt32, 1).Op(operation, Called(Point, Int32));
        int? Passed(CliTypeIdentity parameter) => Reader().Read(Facts(Body(new CilBuilder().Load(1).Load(0)
            .Access(CilOperation.LoadFieldAddress, First).Op(operation, Called(Pair, parameter)).Return())), 2, Point);
        _calls.Borrowing = true;

        Assert.Equal(3, Read(Own));
        Assert.Equal(0, _calls.Asked);
        Assert.Equal(3, Read(code => code.Access(CilOperation.LoadFieldAddress, Nested).Op(operation, Called(Inner))));
        Assert.Equal(3, Passed(CliTypeIdentity.ManagedByReference(Point)));
        Assert.Equal(1, _calls.Asked);
        // Another type's method, and a parameter that refers to another type, read past it.
        Assert.Null(Read(code => code.Op(operation, Called(Inner))));
        Assert.Null(Passed(CliTypeIdentity.ManagedByReference(Int64)));

        _calls.Borrowing = false;
        Assert.Null(Read(Own));
    }

    public static TheoryData<string> OtherUses() =>
    [
        "read as another type", "another type's field", "stored", "stored in an object", "dup", "volatile", "constrained", "left for the next block",
    ];

    [Theory]
    [MemberData(nameof(OtherUses))]
    public void AnythingElseMayKeepIt(string use) => Assert.Null(Read(code => use switch
    {
        "read as another type" => code.Op(CilOperation.LoadObject, Type(Int64)).Op(CilOperation.Pop),
        "another type's field" => code.Access(CilOperation.LoadField, Deep).Op(CilOperation.Pop),
        "stored" => code.Local(CilOperation.StoreLocal, 2),
        "stored in an object" => code.Access(CilOperation.StoreField, X),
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

    private sealed class Calls : IBorrowingCallClassifier
    {
        public bool Borrowing { get; set; }

        public int? Asked { get; private set; }

        public bool Borrows(CilInstruction call, int argument)
        {
            Asked = argument;
            return Borrowing;
        }
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            new[] { X, Nested, Deep }.Single(field => field.Definition.Key == key).Definition;
    }
}
