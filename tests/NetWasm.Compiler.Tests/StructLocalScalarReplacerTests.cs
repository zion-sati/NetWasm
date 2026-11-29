// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

// The struct-local shapes CIL allows that C# reaches only through inlining
// and Unsafe: an address dropped, stores the field's type converts, accesses
// through a field or whole value of another type, a struct of declared size,
// whole copies in and out of a loop that splits its locals, a byref field, a
// struct argument, and the structs whose layout or fields keep them whole.
// StructScalarReplacementCompilationTests and SpanArgumentSplitCompilationTests
// cover the shapes C# writes, against desktop .NET.
public sealed class StructLocalScalarReplacerTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity SByte = CliTypeIdentity.Primitive("i1", CliValueKind.I4);
    private static readonly CliTypeIdentity Single = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly CliTypeIdentity Double = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Named(Assembly, "System", "Object", isValueType: false);

    internal static readonly Struct Pair = new("Pair", 1, ("A", Int32), ("B", Int32));
    internal static readonly Struct Other = new("Other", 2, ("X", Int32));
    private static readonly Struct Mixed = new("Mixed", 3, ("F", Single), ("D", Double), ("S", SByte), ("N", NativeInt), ("R", Object));
    private static readonly Struct Sized = new("Sized", 4, ("A", Int32)) { DeclaredSize = 16 };
    // A span's shape: a byref and a length.
    private static readonly Struct Span = new("Span", 9, ("Reference", CliTypeIdentity.ManagedByReference(Int32)), ("Length", Int32));
    // A struct holding others, as a suspended frame's slots hold an awaited value task: it stays whole itself.
    private static readonly Struct Holder = new("Holder", 10, ("P", Pair.Type), ("S", Sized.Type));
    // A type's statics: a literal, then a static field of the struct.
    private static readonly Struct Statics = new("Statics", 11, ("Literal", Int32), ("P", Pair.Type)) { StaticFields = true };

    public static TheoryData<string> SplitShapes() =>
    [
        "address popped", "floats stored to their fields", "int stored to an sbyte field",
        "sized struct read only by field", "element copy reading one field", "element copy reading a field's address",
        "element copy never read", "element copy copied to another split local", "element copy read whole outside its loop",
        "copy to a whole local outside the loop", "copy from a whole local outside the loop", "copy between whole locals",
        "two whole loads outside the loop", "mixed struct cleared", "reference field read through its address",
        "byref field stored and read", "struct with a byref field cleared", "whole value stored into a field of its type",
        "whole value stored through an address of its type", "whole value loaded from a field of its type",
        "join of a cleared and a built value", "join of three paths", "static field copy reading one field",
        "value read in a loop joined with a whole value",
    ];

    [Theory]
    [MemberData(nameof(SplitShapes))]
    public void ShapeSplitsItsLocal(string shape)
    {
        var body = Shape(shape);

        var rewritten = Replacer().Rewrite(body);

        Assert.NotSame(body, rewritten);
        Assert.True(rewritten.LocalSignatureTypes.Length > body.LocalSignatureTypes.Length);
        Validate(rewritten);
        var expected = shape switch
        {
            "int stored to an sbyte field" => CilOperation.ConvertNumeric,
            _ => (CilOperation?)null,
        };
        if (expected is { } conversion)
        {
            Assert.Contains(rewritten.Instructions, instruction => instruction.Operation == conversion);
        }
        // A whole value stored into or loaded from a field of its type goes field by field through the field's address.
        if (shape.Contains("a field of its type", StringComparison.Ordinal))
        {
            Assert.Contains(rewritten.Instructions, instruction => instruction is
            { Operation: CilOperation.LoadFieldAddress, Operand: CilOperand.FieldInstance { Value: var field } } &&
                field.Definition.Name == "P");
        }
        // Each path copies its value field by field into the join's target, and the join stores nothing.
        if (shape.StartsWith("join", StringComparison.Ordinal))
        {
            Assert.DoesNotContain(rewritten.Instructions, instruction => instruction is
            { Operation: CilOperation.LoadLocal or CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } &&
                local < body.LocalSignatureTypes.Length && body.LocalSignatureTypes[local].Equals(Pair.Type));
        }
        // The copy reads the field through the static field's address.
        if (shape.StartsWith("static field", StringComparison.Ordinal))
        {
            Assert.Contains(rewritten.Instructions, instruction => instruction.Operation == CilOperation.LoadStaticFieldAddress);
        }
        // The join's target stays whole, as its other value does, so the split value's path loads it whole into the join.
        if (shape == "value read in a loop joined with a whole value")
        {
            Assert.Contains(rewritten.Instructions, instruction => instruction is
            { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: 2 } });
        }
        if (shape.StartsWith("whole value", StringComparison.Ordinal))
        {
            Assert.DoesNotContain(rewritten.Instructions, instruction => instruction is
            { Operation: CilOperation.LoadLocal or CilOperation.StoreLocal, Operand: CilOperand.Index { Value: 0 } });
        }
    }

    public static TheoryData<string> WholeShapes() =>
    [
        "value popped", "field of another type", "field address of another type", "address stored to a native int field",
        "clear of another type", "whole load of another type", "sized struct read whole", "sized struct copied",
        "volatile copy through a reference", "whole value's copy stored", "field address read at another width",
        "field address popped", "field address cleared as a struct", "field of its type read from a struct value",
        "volatile store into a field of its type", "sized struct stored into a field of its type",
        "join whose target escapes",
    ];

    [Theory]
    [MemberData(nameof(WholeShapes))]
    public void ShapeKeepsItsLocalWhole(string shape)
    {
        var body = Shape(shape);

        Assert.Same(body, Replacer().Rewrite(body));
    }

    public static TheoryData<string> WholeStructs() =>
    [
        "enum", "explicit layout", "inline array", "intrinsic vector", "numerics vector", "typed reference",
        "struct field", "modified field", "nine fields", "only static and literal fields",
    ];

    // A struct of these layouts or fields keeps its storage.
    [Theory]
    [MemberData(nameof(WholeStructs))]
    public void StructStaysWhole(string kind)
    {
        var shape = kind switch
        {
            "enum" => Pair with { IsEnum = true },
            "explicit layout" => Pair with { Layout = CliTypeLayoutKind.Explicit },
            "inline array" => Pair with { InlineArrayLength = 2 },
            "intrinsic vector" => Pair with { Namespace = "System.Runtime.Intrinsics", Name = "Vector128`1" },
            "numerics vector" => Pair with { Namespace = "System.Numerics", Name = "Vector2" },
            "typed reference" => Pair with { Namespace = "System", Name = "TypedReference" },
            "struct field" => new Struct("Outer", 5, ("Inner", Pair.Type)),
            "modified field" => new Struct("Volatile", 6, ("A", CliTypeIdentity.Modified(Int32,
                CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "IsVolatile", isValueType: false), isRequired: true))),
            "nine fields" => new Struct("Wide", 7, [.. Enumerable.Range(0, StructLocalScalarReplacer.MaximumFields + 1)
                .Select(field => ($"F{field}", Int32))]),
            _ => new Struct("Statics", 8, ("A", Int32)) { StaticFields = true },
        };
        var body = Body([shape.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.LoadFieldAddress, Field(shape, 0))
            .Op(CilOperation.Pop)
            .Return());

        Assert.Same(body, Replacer(shape).Rewrite(body));
    }

    private static CilMethodBody Shape(string shape) => shape switch
    {
        "address popped" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)
            .Read(0, Pair, 0).Return()),
        "floats stored to their fields" => Body([Mixed.Type], code => code
            .Store(0, Mixed, 0, CilOperation.LoadFloat32, 1.5)
            .Store(0, Mixed, 1, CilOperation.LoadFloat64, 2.5)
            .Read(0, Mixed, 1).Op(CilOperation.ConvertInt32).Return()),
        "int stored to an sbyte field" => Body([Mixed.Type], code => code
            .Store(0, Mixed, 2, CilOperation.LoadInt32, 300)
            .Read(0, Mixed, 2).Return()),
        "sized struct read only by field" => Body([Sized.Type], code => code
            .Store(0, Sized, 0, CilOperation.LoadInt32, 1)
            .Read(0, Sized, 0).Return()),
        "element copy reading one field" => Body([Pair.Type], code => code
            .Element(0).Read(0, Pair, 1).Return()),
        "element copy reading a field's address" => Body([Pair.Type], code => code
            .Element(0)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, 1))
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Return()),
        "element copy never read" => Body([Pair.Type], code => code
            .Element(0).Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Op(CilOperation.LoadInt32, 0).Return()),
        "element copy copied to another split local" => Body([Pair.Type, Pair.Type], code => code
            .Element(0).Read(0, Pair, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Read(1, Pair, 0).Return()),
        "element copy read whole outside its loop" => Body([Pair.Type, Pair.Type, Int32], code => code
            .Element(0)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Loop(2, inner => inner.Read(0, Pair, 0).Op(CilOperation.Pop))
            .Op(CilOperation.LoadInt32, 0).Return()),
        // Local 1's address escapes to an access of another type, so it stays whole.
        "copy to a whole local outside the loop" => Body([Pair.Type, Pair.Type, Int32], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Escape(1)
            .Loop(2, inner => inner.Read(0, Pair, 0).Op(CilOperation.Pop))
            .Op(CilOperation.LoadInt32, 0).Return()),
        "copy from a whole local outside the loop" => Body([Pair.Type, Pair.Type, Int32], code => code
            .Escape(1)
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.StoreLocal, 0)
            .Loop(2, inner => inner.Read(0, Pair, 0).Op(CilOperation.Pop))
            .Op(CilOperation.LoadInt32, 0).Return()),
        // Locals 0 and 1 copy between themselves and stay whole beside local 2.
        "copy between whole locals" => Body([Pair.Type, Pair.Type, Pair.Type], code => code
            .Escape(0).Escape(1)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Store(2, Pair, 0, CilOperation.LoadInt32, 1)
            .Read(2, Pair, 0).Return()),
        "two whole loads outside the loop" => Body([Pair.Type, Int32], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Loop(1, inner => inner.Read(0, Pair, 0).Op(CilOperation.Pop))
            .Op(CilOperation.LoadInt32, 0).Return()),
        // As an inlined AsSpan leaves it: a default value on one path, a built one on the other, joined on the stack.
        "join of a cleared and a built value" => Body([Pair.Type, Pair.Type, Pair.Type], code => code
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "build")
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair.Type))
            .Local(CilOperation.LoadLocal, 0).Branch(CilOperation.Branch, "join")
            .Label("build")
            .Store(1, Pair, 0, CilOperation.LoadInt32, 1).Store(1, Pair, 1, CilOperation.LoadInt32, 2)
            .Local(CilOperation.LoadLocal, 1)
            .Label("join").Local(CilOperation.StoreLocal, 2)
            .Read(2, Pair, 1).Return()),
        "join of three paths" => Body([Pair.Type, Pair.Type, Pair.Type, Pair.Type], code => code
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "second")
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1).Local(CilOperation.LoadLocal, 0).Branch(CilOperation.Branch, "join")
            .Label("second").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "third")
            .Store(1, Pair, 1, CilOperation.LoadInt32, 2).Local(CilOperation.LoadLocal, 1).Branch(CilOperation.Branch, "join")
            .Label("third").Store(2, Pair, 0, CilOperation.LoadInt32, 3).Local(CilOperation.LoadLocal, 2)
            .Label("join").Local(CilOperation.StoreLocal, 3)
            .Read(3, Pair, 0).Read(3, Pair, 1).Op(CilOperation.Add).Return()),
        // Local 0's fields are read in a loop, before a join with local 1, whose address escapes: the join's target, local
        // 2, stays whole with local 1, and local 0's copy into it sits outside the loop, so local 0 still splits.
        "value read in a loop joined with a whole value" => Body([Pair.Type, Pair.Type, Pair.Type, Int32], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Loop(3, inner => inner.Read(0, Pair, 0).Op(CilOperation.Pop))
            .Escape(1)
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Local(CilOperation.LoadLocal, 0).Branch(CilOperation.Branch, "join")
            .Label("other").Local(CilOperation.LoadLocal, 1)
            .Label("join").Local(CilOperation.StoreLocal, 2)
            .Read(2, Pair, 1).Return()),
        "static field copy reading one field" => Body([Pair.Type], code => code
            .Op(CilOperation.LoadStaticField, Field(Statics, 1)).Local(CilOperation.StoreLocal, 0)
            .Read(0, Pair, 1).Return()),
        // The join's target stays whole, so the values joined into it do too.
        "join whose target escapes" => Body([Pair.Type, Pair.Type, Pair.Type], code => code
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "build")
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair.Type))
            .Local(CilOperation.LoadLocal, 0).Branch(CilOperation.Branch, "join")
            .Label("build")
            .Store(1, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocal, 1)
            .Label("join").Local(CilOperation.StoreLocal, 2)
            .Escape(2)
            .Op(CilOperation.LoadInt32, 0).Return()),
        "mixed struct cleared" => Body([Mixed.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Mixed.Type))
            .Read(0, Mixed, 3).Op(CilOperation.ConvertInt32).Return()),
        "byref field stored and read" => Body([Span.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 1)
            .Op(CilOperation.StoreField, Field(Span, 0))
            .Read(0, Span, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Return()),
        "struct with a byref field cleared" => Body([Span.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Span.Type))
            .Read(0, Span, 1).Return()),
        "reference field read through its address" => Body([Mixed.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Mixed, 4))
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)).Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, 0).Return()),
        // A deconstruction whose second copy is stored rather than read.
        "whole value's copy stored" => Body([Pair.Type, Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Duplicate).Op(CilOperation.LoadField, Field(Pair, 0))
            .Op(CilOperation.Pop).Local(CilOperation.StoreLocal, 1)
            .Read(0, Pair, 0).Return()),
        "field address read at another width" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, 0))
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int64)).Op(CilOperation.ConvertInt32).Return()),
        "field address popped" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, 0)).Op(CilOperation.Pop)
            .Read(0, Pair, 0).Return()),
        // A field's address cleared as a whole struct clears past the field.
        "field address cleared as a struct" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, 0))
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair.Type))
            .Read(0, Pair, 0).Return()),
        // A suspension saves its awaited value into its frame and restores it once resumed.
        "whole value stored into a field of its type" => Body([Pair.Type, Holder.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Store(0, Pair, 1, CilOperation.LoadInt32, 2)
            .Local(CilOperation.LoadLocalAddress, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.StoreField, Field(Holder, 0))
            .Read(0, Pair, 1).Return()),
        "whole value stored through an address of its type" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadArgument, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair.Type))
            .Read(0, Pair, 0).Return()),
        "whole value loaded from a field of its type" => Body([Pair.Type, Holder.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.LoadField, Field(Holder, 0))
            .Local(CilOperation.StoreLocal, 0)
            .Read(0, Pair, 1).Return()),
        // A struct value's field has no address to read from.
        "field of its type read from a struct value" => Body([Pair.Type, Holder.Type], code => code
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, Field(Holder, 0))
            .Local(CilOperation.StoreLocal, 0)
            .Read(0, Pair, 1).Return()),
        "volatile store into a field of its type" => Body([Pair.Type, Holder.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.Volatile).Op(CilOperation.StoreField, Field(Holder, 0))
            .Read(0, Pair, 0).Return()),
        // Its bytes past the field reach the destination only whole.
        "sized struct stored into a field of its type" => Body([Sized.Type, Holder.Type], code => code
            .Store(0, Sized, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 1).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.StoreField, Field(Holder, 1))
            .Read(0, Sized, 0).Return()),
        "value popped" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Read(0, Pair, 0).Return()),
        // Unsafe.As inlined: the struct read as another.
        "field of another type" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadField, Field(Other, 0)).Return()),
        "field address of another type" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Other, 0))
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)).Return()),
        // A pinned address, as fixed stores it, which only the field keeps.
        "address stored to a native int field" => Body([Mixed.Type, Int32], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocalAddress, 1)
            .Op(CilOperation.StoreField, Field(Mixed, 3))
            .Read(0, Mixed, 3).Op(CilOperation.ConvertInt32).Return()),
        "clear of another type" => Body([Pair.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Other.Type))
            .Read(0, Pair, 0).Return()),
        "whole load of another type" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int64))
            .Op(CilOperation.ConvertInt32).Return()),
        "sized struct read whole" => Body([Sized.Type, Int32], code => code
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Loop(1, inner => inner.Store(0, Sized, 0, CilOperation.LoadInt32, 1))
            .Read(0, Sized, 0).Return()),
        "sized struct copied" => Body([Sized.Type, Sized.Type], code => code
            .Store(0, Sized, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Read(1, Sized, 0).Return()),
        _ => Body([Pair.Type], code => code
            .Local(CilOperation.LoadArgument, 1)
            .Op(CilOperation.Volatile).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair.Type))
            .Local(CilOperation.StoreLocal, 0)
            .Read(0, Pair, 0).Return()),
    };

    // static int Run(Pair pair, ref Pair element), whose pair the code reads
    // through its address: a span argument's Slice and Length, inlined.
    // A System.Numerics vector field is one value: read whole only as a vector of its width (not a narrower vector or
    // a scalar), and its lanes read by their field instances through its address.
    [Fact]
    public void AVectorFieldIsReadWholeAtItsWidthAndByItsLanes()
    {
        var vector4 = CliTypeIdentity.Named(Assembly, "System.Numerics", "Vector4", isValueType: true);
        var vector2 = CliTypeIdentity.Named(Assembly, "System.Numerics", "Vector2", isValueType: true);
        var holder = new Struct("Holder", 10, ("V", vector4));
        var lane = new FieldInstanceModel(
            new FieldDefinitionModel(new(Assembly, 0x04000200), new(Assembly, 0x02000200), "X", CliValueKind.F4, false)
            {
                SignatureType = Single,
            }, vector4, Single);
        var narrow = Body([holder.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(holder, 0))
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(vector2)).Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, 0).Return());
        var lanes = Body([holder.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(holder, 0))
            .Op(CilOperation.LoadField, new CilOperand.FieldInstance(lane)).Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, 0).Return());

        var scalar = Body([holder.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(holder, 0))
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int64)).Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, 0).Return());

        Assert.Same(narrow, Replacer(holder).Rewrite(narrow));
        Assert.Same(scalar, Replacer(holder).Rewrite(scalar));
        var split = Replacer(holder).Rewrite(lanes);
        Assert.NotSame(lanes, split);
        Validate(split);
    }

    [Fact]
    public void StructArgumentSplitsIntoLocalsCopiedOnEntry()
    {
        var body = ArgumentBody([], code => code
            .Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)).Op(CilOperation.LoadField, Field(Pair, 0))
            .Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)).Op(CilOperation.LoadField, Field(Pair, 1))
            .Op(CilOperation.Add).Return());

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.Equal(CilOperation.LoadArgumentAddress, rewritten.Instructions[0].Operation);
        Assert.Single(rewritten.Instructions, instruction => instruction.Operation == CilOperation.LoadArgumentAddress);
        Assert.DoesNotContain(rewritten.Instructions, instruction => instruction.Operation == CilOperation.LoadLocalAddress);
    }

    // A loop back to the first instruction runs the entry copy once.
    [Fact]
    public void BranchToTheFirstInstructionSkipsTheEntryCopy()
    {
        var body = ArgumentBody([], code => code
            .Label("top")
            .Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)).Op(CilOperation.LoadField, Field(Pair, 0))
            .Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)).Op(CilOperation.LoadInt32, 0)
            .Op(CilOperation.StoreField, Field(Pair, 0))
            .Branch(CilOperation.BranchIfTrue, "top")
            .Op(CilOperation.LoadInt32, 0).Return());

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        var target = rewritten.Instructions.Select(instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>().Single().Offset;
        Assert.Contains(rewritten.Instructions[..target], instruction => instruction.Operation == CilOperation.LoadArgumentAddress);
        Assert.DoesNotContain(rewritten.Instructions[target..], instruction =>
            instruction.Operation is CilOperation.LoadArgumentAddress or CilOperation.LoadLocalAddress);
    }

    // starg replaces the argument: a store to its local.
    [Fact]
    public void StoreToAStructArgumentSplits()
    {
        var body = ArgumentBody([], code => code
            .Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair.Type))
            .Local(CilOperation.StoreArgument, 0)
            .Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)).Op(CilOperation.LoadField, Field(Pair, 1))
            .Return());

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.DoesNotContain(rewritten.Instructions, instruction => instruction.Operation == CilOperation.StoreArgument);
        Assert.Single(rewritten.Instructions, instruction => instruction.Operation == CilOperation.LoadArgumentAddress);
    }

    // An argument whose address escapes keeps its storage and needs no copy.
    [Fact]
    public void StructArgumentWhoseAddressEscapesIsUnchanged()
    {
        var body = ArgumentBody([], code => code
            .Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(0))
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Other.Type))
            .Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)).Op(CilOperation.LoadField, Field(Pair, 0))
            .Return());

        Assert.Same(body, Replacer().Rewrite(body));
    }

    private static StructLocalScalarReplacer Replacer(params Struct[] structs)
    {
        var program = new Program([Pair, Other, Mixed, Sized, Span, Holder, Statics, .. structs]);
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var validator = Validator(program);
        return new(graphs, validator,
            new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())), program, program,
            new VectorLaneFields(program, program), new StructLocalJoinFinder(), new StructJoinSplitConstraint(),
            new NetWasm.Compiler.Analysis.StackDepthFitter(graphs, validator), enabled: true);
    }

    private static ITypedStackValidator Validator(Program program) =>
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);

    private static void Validate(CilMethodBody body) =>
        Validator(new Program([])).Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));

    // static int Run(Pair[] elements, ref Pair element): the code, with these locals.
    private static CilMethodBody Body(CliTypeIdentity[] locals, Func<CilBuilder, CilBuilder> write)
    {
        var signature = MethodSignatureModel.Create(Int32, CliTypeIdentity.SzArray(Pair.Type),
            CliTypeIdentity.ManagedByReference(Pair.Type));
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true, signature, 1);
        return new(method, 8, [.. locals.Select(local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    private static CilMethodBody ArgumentBody(CliTypeIdentity[] locals, Func<CilBuilder, CilBuilder> write)
    {
        var signature = MethodSignatureModel.Create(Int32, Pair.Type, CliTypeIdentity.ManagedByReference(Pair.Type));
        var method = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000100), "Run", true, signature, 1);
        return new(method, 8, [.. locals.Select(local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    internal static CilOperand.FieldInstance Field(Struct owner, int field) => new(owner.Instance(field));

    internal sealed record Struct(string Name, int Token, params (string Name, CliTypeIdentity Type)[] Fields)
    {
        public string Namespace { get; init; } = "Fixture";
        public bool IsEnum { get; init; }
        public CliTypeLayoutKind Layout { get; init; } = CliTypeLayoutKind.Sequential;
        public int InlineArrayLength { get; init; }
        public int DeclaredSize { get; init; }
        public bool StaticFields { get; init; }

        public EntityKey Key => new(Assembly, 0x02000000 + Token);

        public CliTypeIdentity Type => CliTypeIdentity.Named(Assembly, "Fixture", Name, isValueType: true);

        public FieldDefinitionModel FieldDefinition(int field) =>
            new(new(Assembly, 0x04000000 + Token * 16 + field), Key, Fields[field].Name, Fields[field].Type.StackKind, StaticFields)
            {
                SignatureType = Fields[field].Type,
                IsLiteral = StaticFields && field == 0,
            };

        public FieldInstanceModel Instance(int field) => new(FieldDefinition(field), Type, Fields[field].Type);

        public TypeDefinitionModel Definition => new(Key, Namespace, Name, true,
            [.. Enumerable.Range(0, Fields.Length).Select(index => FieldDefinition(index).Key)], [])
        {
            IsEnum = IsEnum,
            LayoutKind = Layout,
            InlineArrayLength = InlineArrayLength,
            DeclaredSize = DeclaredSize,
        };
    }

    private sealed class Program(IEnumerable<Struct> structs) :
        ITypeDefinitionResolver, IFieldRepository, ITypeRepository, IMethodRepository
    {
        private readonly Struct[] _structs = [.. structs];

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            _structs.Last(candidate => candidate.Type.Equals(identity)).Definition;

        public FieldDefinitionModel GetField(EntityKey key) => _structs
            .SelectMany(candidate => Enumerable.Range(0, candidate.Fields.Length).Select(candidate.FieldDefinition))
            .Last(field => field.Key == key);

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}

// The struct accesses the tests compose.
internal static class StructLocalCil
{
    extension(CilBuilder code)
    {
        // local.field = value.
        public CilBuilder Store(int local, StructLocalScalarReplacerTests.Struct owner, int field, CilOperation load, double value) =>
            code.Local(CilOperation.LoadLocalAddress, local).Op(load, value)
                .Op(CilOperation.StoreField, StructLocalScalarReplacerTests.Field(owner, field));

        // local.field.
        public CilBuilder Read(int local, StructLocalScalarReplacerTests.Struct owner, int field) =>
            code.Local(CilOperation.LoadLocalAddress, local)
                .Op(CilOperation.LoadField, StructLocalScalarReplacerTests.Field(owner, field));

        // local = elements[0].
        public CilBuilder Element(int local) => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 0)
            .Op(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(StructLocalScalarReplacerTests.Pair.Type))
            .Local(CilOperation.StoreLocal, local);

        // The local's address read as another struct, which keeps it whole.
        public CilBuilder Escape(int local) => code.Local(CilOperation.LoadLocalAddress, local)
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(StructLocalScalarReplacerTests.Other.Type));
    }
}
