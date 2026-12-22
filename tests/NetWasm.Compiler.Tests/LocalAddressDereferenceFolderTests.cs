// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

// The accesses through a primitive, vector or reference local's address that the folder
// turns into the local's own load or store, and those it leaves alone.
// Compilation tests reach it through inlined receivers and out parameters.
public sealed class LocalAddressDereferenceFolderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity UInt64 = CliTypeIdentity.Primitive("u8", CliValueKind.I8);
    private static readonly CliTypeIdentity Vector = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Runtime.Intrinsics", "Vector128`1", isValueType: true), [Int32]);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Fixture", "Other", isValueType: true);
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Assembly, "Fixture", "Shape", isValueType: false);
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Named(Assembly, "Fixture", "Text", isValueType: false);
    private static readonly CliTypeIdentity Single = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly CliTypeIdentity Vector4 = CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Numerics", "Vector4", isValueType: true);
    private static readonly CliTypeIdentity Vector2 = CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Numerics", "Vector2", isValueType: true);
    private static readonly CliTypeIdentity Vector3 = CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Numerics", "Vector3", isValueType: true);

    public static TheoryData<CliTypeIdentity, CilOperation> Zeros() => new()
    {
        { CliTypeIdentity.Primitive("i8", CliValueKind.I8), CilOperation.LoadInt64 },
        { CliTypeIdentity.Primitive("f4", CliValueKind.F4), CilOperation.LoadFloat32 },
        { CliTypeIdentity.Primitive("f8", CliValueKind.F8), CilOperation.LoadFloat64 },
        { CliTypeIdentity.Primitive("bool", CliValueKind.I4), CilOperation.LoadInt32 },
        { CliTypeIdentity.Primitive("i1", CliValueKind.I4), CilOperation.LoadInt32 },
        { CliTypeIdentity.Primitive("char", CliValueKind.I4), CilOperation.LoadInt32 },
        { CliTypeIdentity.Primitive("i2", CliValueKind.I4), CilOperation.LoadInt32 },
    };

    // initobj through the address stores the zero of the local's type.
    [Theory]
    [MemberData(nameof(Zeros))]
    public void ClearingAPrimitiveLocalStoresItsZero(CliTypeIdentity type, CilOperation zero)
    {
        var body = Body([type], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(type)).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(zero, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.StoreLocal, rewritten.Instructions[1].Operation);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[1].Operand);
    }

    // A store through a narrow local's address truncates the value, where a store to the local
    // does not: the folded store converts it first, to the local's width and signedness.
    [Theory]
    [InlineData(CilOperation.StoreObject, "i2", 16, false)]
    [InlineData(CilOperation.StoreField, "i2", 16, false)]
    [InlineData(CilOperation.StoreObject, "u1", 8, true)]
    [InlineData(CilOperation.StoreObject, "i1", 8, false)]
    [InlineData(CilOperation.StoreField, "char", 16, true)]
    [InlineData(CilOperation.StoreObject, "bool", 8, true)]
    public void StoringANarrowLocalThroughItsAddressTruncatesTheValueFirst(CilOperation store, string name, int bits, bool zeroExtends)
    {
        var narrow = CliTypeIdentity.Primitive(name, CliValueKind.I4);
        var body = Body([narrow], code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadInt32, 300)
            .Op(store, store == CilOperation.StoreObject ? new CilOperand.TypeIdentity(narrow) : ValueField(narrow, narrow)).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadInt32, CilOperation.ConvertNumeric, CilOperation.StoreLocal, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.NumericConversion(bits, zeroExtends, false, false, false), rewritten.Instructions[2].Operand);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[3].Operand);
    }

    // CIL has no stind.u1 or stind.u2: a store through a byte's, bool's or char's address names
    // i1 or i2, and writes the same bytes, so it folds, converting to the variable's own type.
    [Theory]
    [InlineData("u1", "i1", 8)]
    [InlineData("bool", "i1", 8)]
    [InlineData("char", "i2", 16)]
    [InlineData("u2", "i2", 16)]
    public void AStoreNamingTheOtherSignednessFoldsAsTheVariablesType(string local, string store, int bits)
    {
        var narrow = CliTypeIdentity.Primitive(local, CliValueKind.I4);
        var body = Body([narrow], code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadInt32, -1)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(CliTypeIdentity.Primitive(store, CliValueKind.I4))).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadInt32, CilOperation.ConvertNumeric, CilOperation.StoreLocal, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.NumericConversion(bits, true, false, false, false), rewritten.Instructions[2].Operand);
    }

    // A load of the other signedness reads the bytes differently from the variable's value, so it
    // stays a load through the address, as does a store of another size.
    [Theory]
    [InlineData(CilOperation.LoadObject, "u1", "i1")]
    [InlineData(CilOperation.LoadObject, "i2", "char")]
    [InlineData(CilOperation.StoreObject, "u2", "i1")]
    [InlineData(CilOperation.StoreObject, "i1", "i2")]
    public void AnAccessOfAnotherTypeStays(CilOperation access, string local, string type)
    {
        var narrow = CliTypeIdentity.Primitive(local, CliValueKind.I4);
        var operand = new CilOperand.TypeIdentity(CliTypeIdentity.Primitive(type, CliValueKind.I4));
        var body = Body([narrow], code => access == CilOperation.LoadObject
            ? code.Local(CilOperation.LoadLocalAddress, 0).Op(access, operand).Op(CilOperation.Pop).Return()
            : code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadInt32, 1).Op(access, operand).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // A narrow variable whose address an access that does not fold keeps (a read as a float here) stays in memory,
    // where its stores truncate: its stores do not fold, a store, a compound assignment's or an argument's, so no
    // store converts its value for nothing and the argument takes no width at entry. An int local folds what it can.
    [Theory]
    [InlineData("char store")]
    [InlineData("char compound assignment")]
    [InlineData("char argument")]
    [InlineData("int store")]
    public void AVariableKeepingAnAddressKeepsItsStoresWhenNarrow(string shape)
    {
        var type = CliTypeIdentity.Primitive(shape.StartsWith("char", StringComparison.Ordinal) ? "char" : "i4", CliValueKind.I4);
        var load = shape.EndsWith("argument", StringComparison.Ordinal) ? CilOperation.LoadArgumentAddress : CilOperation.LoadLocalAddress;
        Func<CilBuilder, CilBuilder> write = code =>
        {
            code.Local(load, 0);
            _ = shape.EndsWith("compound assignment", StringComparison.Ordinal)
                ? code.Op(CilOperation.Duplicate).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(type))
                    .Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
                : code.Op(CilOperation.LoadInt32, 300);
            code.Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(type))
                .Local(load, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Single)).Op(CilOperation.Pop);
            // The argument's method returns an int.
            return (load == CilOperation.LoadArgumentAddress ? code.Op(CilOperation.LoadInt32, 0) : code).Return();
        };
        var body = load == CilOperation.LoadArgumentAddress
            ? ArgumentBody(new MethodDefinitionModel(new(Assembly, 0x06000007), new(Assembly, 0x02000100), "Write", true,
                new MethodSignatureModel(Int32, [type]), 1), null, write)
            : Body([type], write);

        var rewritten = Folder().Rewrite(body);

        if (shape == "int store")
        {
            Assert.Equal(
                [CilOperation.Nop, CilOperation.LoadInt32, CilOperation.StoreLocal, CilOperation.LoadLocalAddress,
                    CilOperation.LoadObject, CilOperation.Pop, CilOperation.Return],
                rewritten.Instructions.Select(static instruction => instruction.Operation));
        }
        else
        {
            Assert.Same(body, rewritten);
        }
    }

    // The same variable's plain read reads the memory its address names, so it still folds, with no conversion, and an
    // argument, read from its frame copy, takes no width at entry.
    [Theory]
    [InlineData(CilOperation.LoadLocalAddress)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    public void AVariableKeepingAnAddressStillFoldsItsReadsWhenNarrow(CilOperation load)
    {
        var type = CliTypeIdentity.Primitive("char", CliValueKind.I4);
        var argument = load == CilOperation.LoadArgumentAddress;
        Func<CilBuilder, CilBuilder> write = code =>
        {
            code.Local(load, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(type)).Op(CilOperation.Pop)
                .Local(load, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Single)).Op(CilOperation.Pop);
            // The argument's method returns an int.
            return (argument ? code.Op(CilOperation.LoadInt32, 0) : code).Return();
        };
        var body = argument
            ? ArgumentBody(new MethodDefinitionModel(new(Assembly, 0x06000008), new(Assembly, 0x02000100), "Read", true,
                new MethodSignatureModel(Int32, [type]), 1), null, write)
            : Body([type], write);

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, argument ? CilOperation.LoadArgument : CilOperation.LoadLocal, CilOperation.Pop, load,
                CilOperation.LoadObject, CilOperation.Pop, .. argument ? [CilOperation.LoadInt32] : Array.Empty<CilOperation>(),
                CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
    }

    // A narrow local is read as it was stored, so its folded load takes no conversion.
    [Fact]
    public void ReadingANarrowLocalThroughItsAddressLoadsTheLocal()
    {
        var narrow = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
        var body = Body([narrow], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(narrow)).Op(CilOperation.Pop).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal([CilOperation.Nop, CilOperation.LoadLocal, CilOperation.Pop, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
    }

    // A native integer's zero depends on the target, so its initobj stays.
    [Fact]
    public void ClearingANativeIntegerLocalStaysAStoreThroughItsAddress()
    {
        var native = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
        var body = Body([native], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(native)).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // A reference variable cleared through its address, as an inlined enumerator's `_current = default` or an out
    // parameter's clear leaves it, stores null to the variable.
    [Theory]
    [InlineData(CilOperation.LoadLocalAddress)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    public void ClearingAReferenceVariableStoresNull(CilOperation load)
    {
        var argument = load == CilOperation.LoadArgumentAddress;
        // The argument's method returns an int.
        Func<CilBuilder, CilBuilder> write = code =>
        {
            code.Local(load, 0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Shape));
            return (argument ? code.Op(CilOperation.LoadInt32, 0) : code).Return();
        };
        var body = argument
            ? ArgumentBody(new MethodDefinitionModel(new(Assembly, 0x06000009), new(Assembly, 0x02000100), "Clear", true,
                new MethodSignatureModel(Int32, [Shape]), 1), null, write)
            : Body([Shape], write);

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.LoadNull, argument ? CilOperation.StoreArgument : CilOperation.StoreLocal,
                .. argument ? [CilOperation.LoadInt32] : Array.Empty<CilOperation>(), CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[1].Operand);
    }

    // A generic out parameter's `value = found`, instantiated over a reference type and inlined, is a stobj of the
    // variable's own type through its address: it becomes the variable's store, and a read its load.
    [Fact]
    public void AReferenceVariablesOwnTypeLoadAndStoreFold()
    {
        var body = Body([Shape], code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadNull)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Shape))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Shape))
            .Op(CilOperation.Pop).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadNull, CilOperation.StoreLocal, CilOperation.Nop, CilOperation.LoadLocal,
                CilOperation.Pop, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
    }

    // A reference's load naming another type stays; so does a clear of a struct local, whose kind no matcher takes.
    [Theory]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.InitializeObject)]
    public void OtherAccessesOfAReferenceOrStructStay(CilOperation access)
    {
        var local = access == CilOperation.InitializeObject ? Other : Shape;
        var body = Body([local], code => access == CilOperation.LoadObject
            ? code.Local(CilOperation.LoadLocalAddress, 0).Op(access, new CilOperand.TypeIdentity(Text)).Op(CilOperation.Pop).Return()
            : code.Local(CilOperation.LoadLocalAddress, 0).Op(access, new CilOperand.TypeIdentity(local)).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // In a method with a local that folds, a struct local's clear, whose kind no matcher takes, stays.
    [Fact]
    public void AStructsClearStaysBesideALocalThatFolds()
    {
        var body = Body([Int32, Other], code => code
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Other))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32))
            .Op(CilOperation.Pop).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.LoadLocalAddress, CilOperation.InitializeObject, CilOperation.Nop, CilOperation.LoadLocal, CilOperation.Pop,
                CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
    }

    // A narrow local read twice folds both reads.
    [Fact]
    public void BothReadsOfANarrowLocalFold()
    {
        var narrow = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
        var body = Body([narrow], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(narrow)).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(narrow)).Op(CilOperation.Pop)
            .Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadLocal, CilOperation.Pop, CilOperation.Nop, CilOperation.LoadLocal, CilOperation.Pop,
                CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
    }

    // Only a whole access through an Unsafe.As view is the variable's: a field read through the view stays, and so does
    // a whole access through a view of a duplicated address, which the view's producer does not name.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AViewsFieldReadOrADuplicatedViewStays(bool duplicated)
    {
        var owner = CliTypeIdentity.Named(new AssemblyIdentity(CoreLibrary.Name), "System.Runtime.CompilerServices", "Unsafe",
            isValueType: false);
        var signature = new MethodSignatureModel(CliTypeIdentity.ManagedByReference(Vector),
            [CliTypeIdentity.ManagedByReference(Vector4)]);
        var view = new MethodInstanceModel(
            new MethodDefinitionModel(new(Assembly, 0x06000009), new(Assembly, 0x02000101), "As", true, signature, 1)
            {
                GenericArity = 2,
            },
            owner, [Vector4, Vector], signature);
        var body = Body([Vector4], code => duplicated
            ? code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Duplicate)
                .Op(CilOperation.Call, new CilOperand.MethodInstance(view))
                .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Vector)).Op(CilOperation.Pop).Op(CilOperation.Pop).Return()
            : code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Call, new CilOperand.MethodInstance(view))
                .Op(CilOperation.LoadField, ValueField(Vector, UInt64)).Op(CilOperation.Pop).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // A matcher that takes an initobj must give the zero it stores: one that gives none is a matcher's fault, which
    // fails rather than folding the clear into nothing.
    [Fact]
    public void AnInitobjMatchedWithoutAZeroFails()
    {
        var body = Body([Int32], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Int32)).Return());

        var failure = Assert.Throws<InvalidOperationException>(() =>
            Folder(new AddressedVariableAccessMatcherRegistry([new ValueOnlyMatcher()])).Rewrite(body));

        Assert.Equal("An initobj through the address of a I4 variable matched with no zero to store.", failure.Message);
    }

    // An inlined Int32 method reads the receiver's m_value through its address.
    [Fact]
    public void ReadingAPrimitivesValueFieldLoadsTheLocal()
    {
        var body = Body([Int32], code => code.Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadField, ValueField(Int32, Int32))
            .Op(CilOperation.Pop).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[2].Operation);
        Assert.Equal(CilOperation.LoadLocal, rewritten.Instructions[3].Operation);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[3].Operand);
    }

    public static TheoryData<string> KeptAccesses() =>
    [
        "another type's field", "a field definition",
    ];

    // Only the local's own value field, as an instantiated field, is the local.
    [Theory]
    [MemberData(nameof(KeptAccesses))]
    public void OtherFieldReadsThroughTheAddressStay(string access)
    {
        var (local, field) = access switch
        {
            "another type's field" => (Int32, (CilOperand)ValueField(Other, Int32)),
            _ => (Int32, new CilOperand.Entity(ValueFieldKey)),
        };
        var body = Body([local], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.LoadField, field).Op(CilOperation.Pop).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // A vector local's field read right after its address reads the local's
    // lane: the address becomes the local's load and the field read stays.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadingAVectorsFieldJustAfterItsAddressLoadsTheLocal(bool numerics)
    {
        var (local, field) = numerics ? (Vector4, ValueField(Vector4, Single)) : (Vector, ValueField(Vector, UInt64));
        var body = Body([local], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.LoadField, field).Op(CilOperation.Pop).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(CilOperation.LoadLocal, rewritten.Instructions[0].Operation);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[0].Operand);
        Assert.Equal(body.Instructions[1], rewritten.Instructions[1]);
    }

    // With another evaluation between them, the local's load would read the
    // value before it, while the field read sees it after.
    [Fact]
    public void ReadingAVectorsFieldAfterOtherWorkStays()
    {
        var body = Body([Vector4], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.Pop)
            .Op(CilOperation.LoadField, ValueField(Vector4, Single)).Op(CilOperation.Pop).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // Only a read of the vector's own field is its lane: a write to the field
    // and a read of another type's field keep the local's address.
    [Fact]
    public void AStoreToAVectorsFieldThroughItsAddressStays()
    {
        var body = Body([Vector4], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.LoadFloat32, 1)
            .Op(CilOperation.StoreField, ValueField(Vector4, Single)).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // A lane named by its token is only read, as by a field instance: a store stays a store through the address.
    [Fact]
    public void AStoreToAVectorsLaneByItsTokenStays()
    {
        // The fixture's fields by token are int32s.
        var body = Body([Vector4], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.StoreField, new CilOperand.Entity(new EntityKey(Assembly, 0x04000020))).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    [Fact]
    public void AnotherTypesFieldReadThroughAVectorsAddressStays()
    {
        var body = Body([Vector4], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.LoadField, ValueField(Vector2, Single)).Op(CilOperation.Pop).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // A view as wide as the local is the local; a Vector2 written into a
    // Vector4's low half keeps its upper half, so it stays a store to memory.
    [Theory]
    [InlineData("Vector4", true)]
    [InlineData("Vector128", true)]
    [InlineData("Vector2", false)]
    [InlineData("Int32", false)]
    public void VectorViewsFoldOnlyAtTheLocalsWidth(string view, bool folds)
    {
        var type = view switch { "Vector4" => Vector4, "Vector128" => Vector, "Int32" => Int32, _ => Vector2 };
        var body = Body([Vector4], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.DefaultValue, new CilOperand.TypeIdentity(type))
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(type)).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(folds ? CilOperation.StoreLocal : CilOperation.StoreObject, rewritten.Instructions[2].Operation);
    }

    // Unsafe.As over a vector local's address views it as another vector of the same width, so a whole store through
    // the view is the local's store. A program's own Unsafe, such as a polyfill, returns whatever address it wrote: the
    // store stays a store through that address.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyCoreLibsUnsafeAsViewsTheLocal(bool coreLib)
    {
        var owner = CliTypeIdentity.Named(coreLib ? new AssemblyIdentity(CoreLibrary.Name) : Assembly,
            "System.Runtime.CompilerServices", "Unsafe", isValueType: false);
        var signature = new MethodSignatureModel(CliTypeIdentity.ManagedByReference(Vector),
            [CliTypeIdentity.ManagedByReference(Vector4)]);
        var view = new MethodInstanceModel(
            new MethodDefinitionModel(new(Assembly, 0x06000009), new(Assembly, 0x02000101), "As", true, signature, 1)
            {
                GenericArity = 2,
            },
            owner, [Vector4, Vector], signature);
        var body = Body([Vector4], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(view))
            .Op(CilOperation.DefaultValue, new CilOperand.TypeIdentity(Vector))
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Vector)).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(coreLib ? CilOperation.StoreLocal : CilOperation.StoreObject, rewritten.Instructions[3].Operation);
    }

    // A Vector3 local is 12 bytes wide: its own view folds, and a Vector3
    // written into a Vector4's low 12 bytes, or a Vector4 over a Vector3,
    // stays a store to memory.
    [Theory]
    [InlineData("Vector3", "Vector3", true)]
    [InlineData("Vector4", "Vector3", false)]
    [InlineData("Vector3", "Vector4", false)]
    [InlineData("Vector3", "Vector2", false)]
    public void Vector3ViewsFoldOnlyAtTwelveBytes(string local, string view, bool folds)
    {
        CliTypeIdentity Type(string name) => name switch { "Vector3" => Vector3, "Vector4" => Vector4, _ => Vector2 };
        var type = Type(view);
        var body = Body([Type(local)], code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.DefaultValue, new CilOperand.TypeIdentity(type))
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(type)).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(CliValueKind.V128, Vector3.StackKind);
        Assert.Equal(folds ? CilOperation.StoreLocal : CilOperation.StoreObject, rewritten.Instructions[2].Operation);
    }

    // x += 1 through a ref local: the address is duplicated for the load and the
    // store, and both become the local's own.
    [Fact]
    public void BothUsesOfADuplicatedAddressBecomeTheLocals()
    {
        var body = Body([Int32], code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Duplicate)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Int32)).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.LoadLocal, CilOperation.LoadInt32, CilOperation.Add,
                CilOperation.StoreLocal, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[2].Operand);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[5].Operand);
    }

    // x = cond ? 1 : 300 through a char's address, pushed before the arms as an inlined callee's caller leaves it: the
    // store at the join folds, converting first.
    [Fact]
    public void AStoreAtAJoinThroughAnAddressPushedBeforeTheArmsFolds()
    {
        var narrow = CliTypeIdentity.Primitive("char", CliValueKind.I4);
        var body = Body([narrow, Int32], code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocal, 1)
            .Branch(CilOperation.BranchIfTrue, "other").Op(CilOperation.LoadInt32, 1).Branch(CilOperation.Branch, "join")
            .Label("other").Op(CilOperation.LoadInt32, 300).Label("join")
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i2", CliValueKind.I4))).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadLocal, CilOperation.BranchIfTrue, CilOperation.LoadInt32, CilOperation.Branch,
                CilOperation.LoadInt32, CilOperation.ConvertNumeric, CilOperation.StoreLocal, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[7].Operand);
        // The arm that branches to the join converts its value too.
        Assert.Equal(new CilOperand.BranchTarget(6), rewritten.Instructions[4].Operand);
    }

    // A read of the address at a join both paths reach with it folds as well.
    [Fact]
    public void AReadAtAJoinThroughAnAddressPushedBeforeItFolds()
    {
        var body = Body([Int32, Int32], code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocal, 1)
            .Branch(CilOperation.BranchIfTrue, "join").Op(CilOperation.Nop).Label("join")
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Op(CilOperation.Pop).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadLocal, CilOperation.BranchIfTrue, CilOperation.Nop, CilOperation.LoadLocal,
                CilOperation.Pop, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[4].Operand);
    }

    // The address also goes to a pop on the other path, which would lose it: it stays.
    [Fact]
    public void AnAddressAPathAlsoDropsStaysAtTheJoin()
    {
        var body = Body([Int32, Int32], code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocal, 1)
            .Branch(CilOperation.BranchIfTrue, "other").Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32))
            .Op(CilOperation.Pop).Return().Label("other").Op(CilOperation.Pop).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // x += cond ? 1 : 2 through x's address: the dup's load folds in its block and its store at the join.
    [Fact]
    public void BothUsesOfADuplicatedAddressFoldAcrossAJoin()
    {
        var body = Body([Int32, Int32], code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Duplicate)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Local(CilOperation.LoadLocal, 1)
            .Branch(CilOperation.BranchIfTrue, "other").Op(CilOperation.LoadInt32, 1).Branch(CilOperation.Branch, "join")
            .Label("other").Op(CilOperation.LoadInt32, 2).Label("join").Op(CilOperation.Add)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Int32)).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.LoadLocal, CilOperation.LoadLocal, CilOperation.BranchIfTrue,
                CilOperation.LoadInt32, CilOperation.Branch, CilOperation.LoadInt32, CilOperation.Add, CilOperation.StoreLocal,
                CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
    }

    // The dup's lower copy is stored through on one path and dropped on the other: its two found uses are not all its
    // uses, so both stay.
    [Fact]
    public void ADuplicatedAddressAPathAlsoDropsStays()
    {
        var body = Body([Int32, Int32], code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Duplicate)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Local(CilOperation.LoadLocal, 1)
            .Branch(CilOperation.BranchIfTrue, "other").Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Int32)).Return()
            .Label("other").Op(CilOperation.Pop).Op(CilOperation.Pop).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // A generic method's body is read through its instance's signature, where the
    // argument is an int rather than a type parameter.
    [Fact]
    public void AnArgumentOfAGenericInstanceFoldsByTheInstancesSignature()
    {
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000100), "Read", true,
            new MethodSignatureModel(Int32, [CliTypeIdentity.GenericParameter(method: true, 0)]), 1);
        var instance = new MethodInstanceModel(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Program", isValueType: false),
            [Int32], new MethodSignatureModel(Int32, [Int32]));
        var body = ArgumentBody(definition, instance, code => code.Local(CilOperation.LoadArgumentAddress, 0)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.LoadArgument, rewritten.Instructions[1].Operation);
        Assert.Equal(new CilOperand.Index(0), rewritten.Instructions[1].Operand);
    }

    // An instance method's `this` is already an address, so its address stays.
    [Fact]
    public void ThisKeepsItsAddress()
    {
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000004), new(Assembly, 0x02000100), "Read", false,
            new MethodSignatureModel(Int32, []), 1);
        var body = ArgumentBody(definition, null, code => code.Local(CilOperation.LoadArgumentAddress, 0)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Return());

        Assert.Same(body, Folder().Rewrite(body));
    }

    // A narrow argument holds what its caller passed, which its frame copy truncates for every
    // read: once its address folds, the argument takes its width at entry, before any read.
    [Fact]
    public void AFoldedNarrowArgumentTakesItsWidthOnceAtEntry()
    {
        var shortType = CliTypeIdentity.Primitive("i2", CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000003), new(Assembly, 0x02000100), "Read", true,
            new MethodSignatureModel(Int32, [shortType]), 1);
        var body = ArgumentBody(definition, null, code => code.Local(CilOperation.LoadArgumentAddress, 0)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(shortType)).Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.Add).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.ConvertNumeric, CilOperation.StoreArgument, CilOperation.Nop,
                CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.Add, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.NumericConversion(16, false, false, false, false), rewritten.Instructions[1].Operand);
    }

    // The entry conversion runs once: a branch back to the body's first instruction lands after it.
    [Fact]
    public void ABranchToTheStartLandsAfterTheEntryConversion()
    {
        var byteType = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000005), new(Assembly, 0x02000100), "Loop", true,
            new MethodSignatureModel(Int32, [byteType]), 1);
        var body = ArgumentBody(definition, null, code => code.Label("start").Local(CilOperation.LoadArgumentAddress, 0)
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(byteType)).Branch(CilOperation.BranchIfTrue, "start")
            .Op(CilOperation.LoadInt32, 0d).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(CilOperation.StoreArgument, rewritten.Instructions[2].Operation);
        Assert.Equal(CilOperation.BranchIfTrue, rewritten.Instructions[5].Operation);
        Assert.Equal(new CilOperand.BranchTarget(3), rewritten.Instructions[5].Operand);
    }

    // A narrow argument stored through its address is truncated before the store as well.
    [Fact]
    public void StoringANarrowArgumentThroughItsAddressTruncatesTheValueFirst()
    {
        var byteType = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000006), new(Assembly, 0x02000100), "Write", true,
            new MethodSignatureModel(Int32, [byteType]), 1);
        var body = ArgumentBody(definition, null, code => code.Local(CilOperation.LoadArgumentAddress, 0)
            .Op(CilOperation.LoadInt32, 300).Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(byteType))
            .Local(CilOperation.LoadArgument, 0).Return());

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.ConvertNumeric, CilOperation.StoreArgument, CilOperation.Nop,
                CilOperation.LoadInt32, CilOperation.ConvertNumeric, CilOperation.StoreArgument, CilOperation.LoadArgument,
                CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
    }

    private static CilMethodBody ArgumentBody(
        MethodDefinitionModel method,
        MethodInstanceModel? instance,
        Func<CilBuilder, CilBuilder> write) =>
        new(method, 8, [], write(new CilBuilder()).Build()) { MethodInstance = instance };

    private static readonly EntityKey ValueFieldKey = new(Assembly, 0x04000001);

    private static CilOperand.FieldInstance ValueField(CliTypeIdentity owner, CliTypeIdentity type) =>
        new(new FieldInstanceModel(Field(type), owner, type));

    private static FieldDefinitionModel Field(CliTypeIdentity type) =>
        new(ValueFieldKey, new(Assembly, 0x02000001), "m_value", type.StackKind, false) { SignatureType = type };

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var program = new Program();
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var matchers = Matchers(program);
        var origins = new StackValueOriginAnalysis();
        var variables = new AddressedVariableReader(new SlotDeclaredTypeReader(new ArgumentTypeReader()));
        var narrowing = new NarrowingConversionSelector();

        Assert.Throws<ArgumentNullException>(() => new LocalAddressDereferenceFolder(null!, stacks, matchers, origins, variables, narrowing, true));
        Assert.Throws<ArgumentNullException>(() => new LocalAddressDereferenceFolder(graphs, null!, matchers, origins, variables, narrowing, true));
        Assert.Throws<ArgumentNullException>(() => new LocalAddressDereferenceFolder(graphs, stacks, null!, origins, variables, narrowing, true));
        Assert.Throws<ArgumentNullException>(() => new LocalAddressDereferenceFolder(graphs, stacks, matchers, null!, variables, narrowing, true));
        Assert.Throws<ArgumentNullException>(() => new LocalAddressDereferenceFolder(graphs, stacks, matchers, origins, null!, narrowing, true));
        Assert.Throws<ArgumentNullException>(() => new LocalAddressDereferenceFolder(graphs, stacks, matchers, origins, variables, null!, true));
    }

    private static LocalAddressDereferenceFolder Folder() => Folder(Matchers(new Program()));

    private static LocalAddressDereferenceFolder Folder(IAddressedVariableAccessMatcherResolver matchers)
    {
        var program = new Program();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            matchers, new StackValueOriginAnalysis(), new AddressedVariableReader(new SlotDeclaredTypeReader(new ArgumentTypeReader())),
            new NarrowingConversionSelector(), enabled: true);
    }

    private static AddressedVariableAccessMatcherRegistry Matchers(Program program) =>
        new([new PrimitiveVariableAccessMatcher(), new VectorVariableAccessMatcher(new VectorLaneFields(program, program)),
            new ReferenceVariableAccessMatcher()]);

    private static CilMethodBody Body(CliTypeIdentity[] locals, Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new(method, 8, [.. locals.Select(local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    private sealed class ValueOnlyMatcher : IAddressedVariableAccessMatcher
    {
        public ImmutableArray<CliValueKind> Kinds { get; } = [CliValueKind.I4];

        public WholeVariableAccess? Match(CilInstruction access, CliTypeIdentity variable) => WholeVariableAccess.Value;
    }

    private sealed class Program : ITypeDefinitionResolver, IFieldRepository, ITypeRepository, IMethodRepository
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => Field(Int32);

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
