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
// struct argument, a struct field split in a later round, by-reference locals
// holding an address, and the structs whose layout or fields keep them whole.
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
    // A struct holding one that splits in its turn, as an enumerator holds its span.
    private static readonly Struct Nest = new("Nest", 12, ("P", Pair.Type), ("C", Int32));
    private static readonly CliTypeIdentity PairReference = CliTypeIdentity.ManagedByReference(Pair.Type);

    public static TheoryData<string> SplitShapes() =>
    [
        "address popped", "floats stored to their fields", "int stored to an sbyte field",
        "sized struct read only by field", "element copy reading one field", "element copy reading a field's address",
        "element copy never read", "element copy copied to another split local", "element copy read whole outside its loop",
        "copy to a whole local outside the loop", "copy from a whole local outside the loop", "copy between whole locals",
        "two whole loads outside the loop", "mixed struct cleared", "reference field read through its address",
        "byref field stored and read", "pointer stored to a byref field", "struct with a byref field cleared", "whole value stored into a field of its type",
        "whole value stored through an address of its type", "whole value loaded from a field of its type",
        "join of a cleared and a built value", "join of three paths", "static field copy reading one field",
        "value read in a loop joined with a whole value", "nested field written and read through its address",
        "nested struct cleared", "nested field cleared through its address", "nested field stored whole",
        "nested field read whole", "nested field read whole through its address", "nested struct read whole outside its loop",
        "local's address held by a by-reference local", "field's address held by a by-reference local",
        "local's address held past a join by a by-reference local", "held address across a branch",
        "element copied along a chain", "argument's address held beside a split local",
        "mixed struct read whole outside its loop", "field stored at a join through its address",
        "field added to at a join through a dup of its address", "field's address taken past a join",
        "whole value stored through another local's address", "whole value stored at a join through another local's address",
        "whole value stored through its own address",
    ];

    // ldfld may name a static field, whose value has nothing to do with the object: such a copy stays whole.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStaticFieldReadThroughAnObjectIsNoSource(bool byDefinition)
    {
        var body = Body([Pair.Type], code => code
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadField, Field(Statics, 1)).Local(CilOperation.StoreLocal, 0)
            .Read(0, Pair, 1).Return());
        if (byDefinition) body = FieldNames.ByDefinition(body);

        Assert.Equal(body.Instructions, Replacer().Rewrite(body).Instructions);
    }

    // IL names a field of a type that is not generic by its definition alone, and a constructed type's by its instance:
    // both are the same field.
    [Theory]
    [MemberData(nameof(SplitShapes))]
    public void AFieldNamedByItsDefinitionSplitsAsItsInstanceDoes(string shape)
    {
        var body = Shape(shape);

        var rewritten = Replacer().Rewrite(FieldNames.ByDefinition(body));

        Assert.Equal(FieldNames.ByDefinition(Replacer().Rewrite(body)).Instructions, FieldNames.ByDefinition(rewritten).Instructions);
    }

    // What the replacer keeps keeps its call sites; what it writes in place of a struct access names no call.
    // An earlier pass may have given an instruction a line of its own, as the copy of a loop has.
    [Fact]
    public void WhatAnInstructionBecomesKeepsItsLine()
    {
        var body = Shape("floats stored to their fields");
        body = body with
        {
            Instructions = [.. body.Instructions.Select(static instruction => instruction with { SequencePointOffset = 1000 + instruction.Offset })],
        };

        var rewritten = Replacer().Rewrite(body);

        Assert.NotSame(body, rewritten);
        Assert.All(rewritten.Instructions, static instruction => Assert.Equal(1000 + instruction.SourceOffset, instruction.LineOffset));
    }

    [Fact]
    public void KeptInstructionsKeepTheirCallSites()
    {
        var body = CallSiteStamps.Stamp(Shape("floats stored to their fields"));

        var rewritten = Replacer().Rewrite(body);

        var copies = Enumerable.Range(0, body.Instructions.Length).Select(index => CallSiteStamps.Copies(body, rewritten, index)).ToArray();
        Assert.All(copies, count => Assert.InRange(count, 0, 1));
        Assert.Equal(1, copies[^1]);
        Assert.Contains(0, copies);
    }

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
        // Both rounds leave no address of a local or a field: each access is to a scalar local.
        if (shape is "nested field written and read through its address" or "nested struct cleared" or
            "nested field cleared through its address" or "local's address held by a by-reference local" or
            "field's address held by a by-reference local" or "local's address held past a join by a by-reference local" or
            "held address across a branch" or "whole value stored through another local's address" or
            "whole value stored at a join through another local's address")
        {
            Assert.DoesNotContain(rewritten.Instructions, instruction =>
                instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadFieldAddress or CilOperation.InitializeObject);
            Assert.DoesNotContain(rewritten.Instructions, instruction => instruction is
            { Operation: CilOperation.LoadLocal or CilOperation.StoreLocal, Operand: CilOperand.Index { Value: 0 or 1 } });
        }
        // The self copy moves each field onto itself, past local 0's lanes.
        if (shape == "whole value stored through its own address")
        {
            Assert.DoesNotContain(rewritten.Instructions, static instruction =>
                instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.StoreObject ||
                instruction is { Operation: CilOperation.LoadLocal or CilOperation.StoreLocal, Operand: CilOperand.Index { Value: 0 } });
        }
        // Each copy along the chain is field by field.
        if (shape == "element copied along a chain")
        {
            Assert.DoesNotContain(rewritten.Instructions, instruction => instruction is
            { Operation: CilOperation.LoadLocal or CilOperation.StoreLocal, Operand: CilOperand.Index { Value: < 3 } });
        }
        // The argument's holder stays as it was beside the split local.
        if (shape == "argument's address held beside a split local")
        {
            Assert.Contains(rewritten.Instructions, instruction => instruction is
            { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: 1 } });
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
        "whole value stored through an address at a join another value reaches",
        "clear of another type", "whole load of another type", "sized struct read whole", "sized struct copied",
        "volatile copy through a reference", "whole value's copy stored", "field address read at another width",
        "field address popped", "field address cleared as a struct", "field of its type read from a struct value",
        "volatile store into a field of its type", "sized struct stored into a field of its type",
        "join whose target escapes", "nested field address cleared as another struct", "nested field read as another struct's field",
        "field of another struct read through a field's address", "inner field address read at another width",
        "held address stored twice", "held address joined", "held address passed on",
        "address stored through on one path and popped on the other", "addresses of two locals meeting at a join",
        "address stored through on one path and escaping on the other", "field's address stored through or popped",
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
        "struct field of declared size", "struct fields past the leaf limit", "modified struct field", "modified field",
        "nine fields", "only static and literal fields",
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
            "struct field of declared size" => new Struct("Outer", 5, ("Inner", Sized.Type), ("C", Int32)),
            // Four pairs and an int: nine scalars.
            "struct fields past the leaf limit" => new Struct("Wide", 5, ("P", Pair.Type), ("Q", Pair.Type), ("R", Pair.Type),
                ("S", Pair.Type), ("C", Int32)),
            "modified struct field" => new Struct("Outer", 5, ("Inner", CliTypeIdentity.Modified(Pair.Type,
                CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "IsVolatile", isValueType: false), isRequired: true))),
            "modified field" => new Struct("Volatile", 6, ("A", CliTypeIdentity.Modified(Int32,
                CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "IsVolatile", isValueType: false), isRequired: true))),
            "nine fields" => new Struct("Wide", 7, [.. Enumerable.Range(0, StructSplitShapes.MaximumFields + 1)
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
        // p.A = cond ? 1 : 2 with p's address pushed before the arms, as an inlined callee's branches leave it.
        "field stored at a join through its address" => Body([Pair.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.Branch, "join")
            .Label("other").Op(CilOperation.LoadInt32, 2)
            .Label("join").Op(CilOperation.StoreField, Field(Pair, 0)).Read(0, Pair, 0).Return()),
        // p = q through p's address, as an inlined out parameter's store leaves it: a copy between two split locals.
        "whole value stored through another local's address" => Body([Pair.Type, Pair.Type], code => code
            .Store(1, Pair, 0, CilOperation.LoadInt32, 1).Store(1, Pair, 1, CilOperation.LoadInt32, 2)
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair.Type))
            .Read(0, Pair, 1).Return()),
        // p = p through p's address: a copy of each field onto itself.
        "whole value stored through its own address" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1).Store(0, Pair, 1, CilOperation.LoadInt32, 2)
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair.Type))
            .Read(0, Pair, 1).Return()),
        // p = cond ? r : q through p's address, q loaded just before the store and r arriving by the branch to it: the
        // store takes either, so it is no copy of q.
        "whole value stored through an address at a join another value reaches" => Body([Pair.Type, Pair.Type, Pair.Type], code => code
            .Store(1, Pair, 0, CilOperation.LoadInt32, 1).Store(2, Pair, 0, CilOperation.LoadInt32, 2)
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocal, 2)
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "join")
            .Op(CilOperation.Pop).Local(CilOperation.LoadLocal, 1)
            .Label("join").Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair.Type))
            .Read(0, Pair, 0).Return()),
        // The same store at the join of the arms that build q, p's address pushed before them, as an inlined
        // TryGetSpan stores its span.
        "whole value stored at a join through another local's address" => Body([Pair.Type, Pair.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Store(1, Pair, 0, CilOperation.LoadInt32, 1).Store(1, Pair, 1, CilOperation.LoadInt32, 2)
            .Branch(CilOperation.Branch, "join")
            .Label("other").Local(CilOperation.LoadLocalAddress, 1)
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair.Type))
            .Label("join").Local(CilOperation.LoadLocal, 1).Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair.Type))
            .Read(0, Pair, 1).Return()),
        // p.A += cond ? 1 : 2: the dup's read is in its block and its store past the join.
        "field added to at a join through a dup of its address" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 3)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Duplicate).Op(CilOperation.LoadField, Field(Pair, 0))
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.Branch, "join")
            .Label("other").Op(CilOperation.LoadInt32, 2)
            .Label("join").Op(CilOperation.Add).Op(CilOperation.StoreField, Field(Pair, 0)).Read(0, Pair, 0).Return()),
        // p.B's address pushed before a conditional and stored through after it.
        "field's address taken past a join" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 3)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, 1))
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.Branch, "join")
            .Label("other").Op(CilOperation.LoadInt32, 2)
            .Label("join").Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Int32)).Read(0, Pair, 1).Return()),
        // The address is stored through on one path and dropped on the other: its consumers are not one access.
        "address stored through on one path and popped on the other" => Body([Pair.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, Field(Pair, 0)).Branch(CilOperation.Branch, "end")
            .Label("other").Op(CilOperation.Pop)
            .Label("end").Read(0, Pair, 0).Return()),
        // The address is stored through on one path and stored to the by-reference argument on the other, which no plan
        // takes: the access is not all that takes it.
        "address stored through on one path and escaping on the other" => Body([Pair.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, Field(Pair, 0)).Branch(CilOperation.Branch, "end")
            .Label("other").Local(CilOperation.StoreArgument, 1)
            .Label("end").Read(0, Pair, 0).Return()),
        // p.B's address, pushed before a conditional, is stored through on one path and dropped on the other.
        "field's address stored through or popped" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 3)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, 1))
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Int32)).Branch(CilOperation.Branch, "end")
            .Label("other").Op(CilOperation.Pop)
            .Label("end").Read(0, Pair, 1).Return()),
        // (cond ? ref p : ref q).A = 1: the store's address comes from either local.
        "addresses of two locals meeting at a join" => Body([Pair.Type, Pair.Type], code => code
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Local(CilOperation.LoadLocalAddress, 0).Branch(CilOperation.Branch, "join")
            .Label("other").Local(CilOperation.LoadLocalAddress, 1)
            .Label("join").Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, Field(Pair, 0))
            .Read(0, Pair, 0).Read(1, Pair, 0).Op(CilOperation.Add).Return()),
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
        // A span built over a pointer, as ReadOnlySpan<T>(void*, int) builds a UTF-8 literal's or a stackalloc's.
        "pointer stored to a byref field" => Body([Span.Type, NativeInt], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocal, 1)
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
        "nested field written and read through its address" => Body([Nest.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, Field(Pair, 0))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadField, Field(Pair, 0)).Return()),
        "nested struct cleared" => Body([Nest.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Nest.Type))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadField, Field(Pair, 1))
            .Read(0, Nest, 1).Op(CilOperation.Add).Return()),
        "nested field cleared through its address" => Body([Nest.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair.Type))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadField, Field(Pair, 0)).Return()),
        // `outer.P = pair`, as an enumerator's constructor stores its span.
        "nested field stored whole" => Body([Nest.Type, Pair.Type], code => code
            .Store(1, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadLocal, 1).Op(CilOperation.StoreField, Field(Nest, 0))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadField, Field(Pair, 0)).Return()),
        "nested field read whole" => Body([Nest.Type, Pair.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, Field(Pair, 0))
            .Read(0, Nest, 0).Local(CilOperation.StoreLocal, 1)
            .Read(1, Pair, 0).Return()),
        "nested field read whole through its address" => Body([Nest.Type, Pair.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, Field(Pair, 0))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair.Type)).Local(CilOperation.StoreLocal, 1)
            .Read(1, Pair, 0).Return()),
        // Built whole in the first round's temporary, which the next round leaves whole.
        "nested struct read whole outside its loop" => Body([Nest.Type, Int32], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, Field(Pair, 0))
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Loop(1, inner => inner.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
                .Op(CilOperation.LoadField, Field(Pair, 0)).Op(CilOperation.Pop))
            .Op(CilOperation.LoadInt32, 0).Return()),
        // `ref var pair = ref local`, as an inlined call's spill of its receiver.
        "local's address held by a by-reference local" => Body([Pair.Type, PairReference], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreField, Field(Pair, 0))
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, Field(Pair, 0)).Return()),
        // An inlined call's spill of its by-reference argument, `Set(ref local, elements != null ? 2 : 1)`: the address
        // is pushed before the conditional's arms and stored to the by-reference local past their join.
        "local's address held past a join by a by-reference local" => Body([Pair.Type, PairReference, Int32], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "two")
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.Branch, "join")
            .Label("two").Op(CilOperation.LoadInt32, 2)
            .Label("join").Local(CilOperation.StoreLocal, 2).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 2).Op(CilOperation.StoreField, Field(Pair, 0))
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, Field(Pair, 0)).Return()),
        // `ref var pair = ref outer.P`, as an inlined indexer's spill of a span field: the first round leaves the
        // by-reference local the field local's address, which the second takes.
        "field's address held by a by-reference local" => Body([Nest.Type, PairReference], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.StoreField, Field(Pair, 1))
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, Field(Pair, 1)).Return()),
        // An element copied twice before one copy's field is read.
        "element copied along a chain" => Body([Pair.Type, Pair.Type, Pair.Type], code => code
            .Element(0)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.StoreLocal, 2)
            .Read(2, Pair, 1).Return()),
        "argument's address held beside a split local" => Body([Pair.Type, PairReference], code => code
            .Local(CilOperation.LoadArgument, 1).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, Field(Pair, 0)).Op(CilOperation.Pop)
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Read(0, Pair, 0).Return()),
        // Five scalars: more than a call takes from lanes.
        "mixed struct read whole outside its loop" => Body([Mixed.Type, Int32], code => code
            .Store(0, Mixed, 0, CilOperation.LoadFloat32, 1.5)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Loop(1, inner => inner.Read(0, Mixed, 0).Op(CilOperation.Pop))
            .Op(CilOperation.LoadInt32, 0).Return()),
        "nested field address cleared as another struct" => Body([Nest.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Other.Type))
            .Read(0, Nest, 1).Return()),
        "nested field read as another struct's field" => Body([Nest.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadField, Field(Other, 0)).Return()),
        "field of another struct read through a field's address" => Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, 0))
            .Op(CilOperation.LoadField, Field(Other, 0)).Return()),
        "inner field address read at another width" => Body([Nest.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Nest, 0))
            .Op(CilOperation.LoadFieldAddress, Field(Pair, 0))
            .Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int64)).Op(CilOperation.ConvertInt32).Return()),
        "held address stored twice" => Body([Pair.Type, PairReference], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, Field(Pair, 0)).Return()),
        // One store of the address either path pushes, where the paths join.
        "held address joined" => Body([Pair.Type, PairReference], code => code
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Local(CilOperation.LoadLocalAddress, 0).Branch(CilOperation.Branch, "join")
            .Label("other").Local(CilOperation.LoadLocalAddress, 0)
            .Label("join").Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, Field(Pair, 0)).Return()),
        // The address pushed before a branch to the block its store lies within, which both paths reach with it.
        "held address across a branch" => Body([Pair.Type, PairReference], code => code
            .Local(CilOperation.LoadLocalAddress, 0)
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "store")
            .Label("store").Op(CilOperation.Nop).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, Field(Pair, 0)).Return()),
        "held address passed on" => Body([Pair.Type, PairReference], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Other.Type))
            .Read(0, Pair, 0).Return()),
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
    // A copy between two split locals is field by field at its store, also with work between its load and its store that
    // leaves the source alone, as span.BinarySearch(_value) reads the value after loading the span: here the elements'
    // length, a division and another local's store. No whole value of the pair remains.
    [Theory]
    [InlineData("length")]
    [InlineData("division")]
    public void ACopySpanningWorkThatLeavesItsSourceIsFieldByField(string between)
    {
        var body = Body([Pair.Type, Pair.Type, Int32], code =>
        {
            code.Store(0, Pair, 0, CilOperation.LoadInt32, 1).Store(0, Pair, 1, CilOperation.LoadInt32, 2)
                .Local(CilOperation.LoadLocal, 0);
            if (between == "length")
            {
                code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadArrayLength).Op(CilOperation.ConvertInt32);
            }
            else
            {
                code.Op(CilOperation.LoadInt32, 7).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Divide);
            }
            return code.Local(CilOperation.StoreLocal, 2).Local(CilOperation.StoreLocal, 1).Read(1, Pair, 0).Return();
        });

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.DoesNotContain(rewritten.Instructions, instruction => instruction is
        { Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } &&
            rewritten.LocalSignatureTypes[local].Equals(Pair.Type));
    }

    // Work between that writes the source, through its address, through a by-reference local holding its address or a
    // field's, or by a whole store, would change what a copy at the store reads, so the copy loads the source where the
    // IL does.
    [Theory]
    [InlineData("field store")]
    [InlineData("whole store")]
    [InlineData("field store through a holder")]
    [InlineData("clear through a holder")]
    [InlineData("store through a field's holder")]
    public void ACopySpanningAWriteToItsSourceLoadsItWhereTheILDoes(string write)
    {
        var body = Body([Pair.Type, Pair.Type, Pair.Type, PairReference, CliTypeIdentity.ManagedByReference(Int32)], code =>
        {
            code.Store(0, Pair, 0, CilOperation.LoadInt32, 1).Store(0, Pair, 1, CilOperation.LoadInt32, 2)
                .Store(2, Pair, 0, CilOperation.LoadInt32, 3).Store(2, Pair, 1, CilOperation.LoadInt32, 4);
            // Local 3 holds local 0's address, local 4 its first field's.
            if (write.EndsWith("a holder", StringComparison.Ordinal))
            {
                code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 3);
            }
            if (write.EndsWith("field's holder", StringComparison.Ordinal))
            {
                code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, 0))
                    .Local(CilOperation.StoreLocal, 4);
            }
            code.Local(CilOperation.LoadLocal, 0);
            _ = write switch
            {
                "field store" => code.Store(0, Pair, 0, CilOperation.LoadInt32, 5),
                "whole store" => code.Local(CilOperation.LoadLocal, 2).Local(CilOperation.StoreLocal, 0),
                "field store through a holder" => code.Local(CilOperation.LoadLocal, 3).Op(CilOperation.LoadInt32, 5)
                    .Op(CilOperation.StoreField, Field(Pair, 0)),
                "clear through a holder" => code.Local(CilOperation.LoadLocal, 3)
                    .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair.Type)),
                _ => code.Local(CilOperation.LoadLocal, 4).Op(CilOperation.LoadInt32, 5)
                    .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Int32)),
            };
            return code.Local(CilOperation.StoreLocal, 1).Read(1, Pair, 0).Return();
        });

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        // The value the copy stores is the one loaded before the write: local 0 stays whole, or a whole load of its
        // fields fills a temporary of the pair's type ahead of the write.
        Assert.Contains(rewritten.Instructions, instruction => instruction is
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } &&
            rewritten.LocalSignatureTypes[local].Equals(Pair.Type));
    }

    // A field read of a whole load reads the field's local, as the load would have, when nothing between the two writes
    // the local: no work, another local's field store, arithmetic into another local. No whole value of the pair
    // remains.
    [Theory]
    [InlineData("nothing")]
    [InlineData("another local's field")]
    [InlineData("arithmetic")]
    public void AFieldReadOfAWholeLoadPastWorkThatLeavesItsLocalReadsTheFieldsLocal(string between)
    {
        var body = Body([Pair.Type, Pair.Type, Int32], code =>
        {
            code.Store(0, Pair, 0, CilOperation.LoadInt32, 1).Store(0, Pair, 1, CilOperation.LoadInt32, 2)
                .Store(1, Pair, 0, CilOperation.LoadInt32, 3).Store(1, Pair, 1, CilOperation.LoadInt32, 4)
                .Local(CilOperation.LoadLocal, 0);
            _ = between switch
            {
                "nothing" => code,
                "another local's field" => code.Store(1, Pair, 0, CilOperation.LoadInt32, 5),
                _ => code.Op(CilOperation.LoadInt32, 7).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Divide)
                    .Local(CilOperation.StoreLocal, 2),
            };
            return code.Op(CilOperation.LoadField, Field(Pair, 0)).Read(1, Pair, 1).Op(CilOperation.Add).Return();
        });

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.DoesNotContain(rewritten.Instructions, instruction => instruction is
        { Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } &&
            rewritten.LocalSignatureTypes[local].Equals(Pair.Type));
    }

    // A write to the local between a whole load and its field read, through its address, through a by-reference local
    // holding its address or a field's, or by a whole store, comes after the value the load took: the field read reads
    // that value, so the load stays whole (through a temporary of the pair's type ahead of the write) and the field read
    // takes the field from it.
    [Theory]
    [InlineData("field store")]
    [InlineData("clear")]
    [InlineData("whole store through its address")]
    [InlineData("whole store")]
    [InlineData("field store through a holder")]
    [InlineData("store through a field's holder")]
    public void AFieldReadOfAWholeLoadPastAWriteToItsLocalReadsTheValueTheLoadTook(string write)
    {
        var body = Body([Pair.Type, Pair.Type, Pair.Type, PairReference, CliTypeIdentity.ManagedByReference(Int32)], code =>
        {
            code.Store(0, Pair, 0, CilOperation.LoadInt32, 1).Store(0, Pair, 1, CilOperation.LoadInt32, 2)
                .Store(2, Pair, 0, CilOperation.LoadInt32, 3).Store(2, Pair, 1, CilOperation.LoadInt32, 4);
            // Local 3 holds local 0's address, local 4 its first field's.
            if (write.EndsWith("a holder", StringComparison.Ordinal))
            {
                code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreLocal, 3);
            }
            if (write.EndsWith("field's holder", StringComparison.Ordinal))
            {
                code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadFieldAddress, Field(Pair, 0))
                    .Local(CilOperation.StoreLocal, 4);
            }
            code.Local(CilOperation.LoadLocal, 0);
            _ = write switch
            {
                "field store" => code.Store(0, Pair, 0, CilOperation.LoadInt32, 5),
                "clear" => code.Local(CilOperation.LoadLocalAddress, 0)
                    .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair.Type)),
                "whole store through its address" => code.Local(CilOperation.LoadLocalAddress, 0)
                    .Local(CilOperation.LoadLocal, 2).Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair.Type)),
                "whole store" => code.Local(CilOperation.LoadLocal, 2).Local(CilOperation.StoreLocal, 0),
                "field store through a holder" => code.Local(CilOperation.LoadLocal, 3).Op(CilOperation.LoadInt32, 5)
                    .Op(CilOperation.StoreField, Field(Pair, 0)),
                _ => code.Local(CilOperation.LoadLocal, 4).Op(CilOperation.LoadInt32, 5)
                    .Op(CilOperation.StoreObject, new CilOperand.TypeIdentity(Int32)),
            };
            return code.Op(CilOperation.LoadField, Field(Pair, 0)).Read(0, Pair, 0).Op(CilOperation.Add).Return();
        });

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.Contains(rewritten.Instructions, instruction => instruction is
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } &&
            rewritten.LocalSignatureTypes[local].Equals(Pair.Type));
        Assert.Contains(rewritten.Instructions, instruction => instruction is
        { Operation: CilOperation.LoadField, Operand: CilOperand.FieldInstance { Value: var field } } &&
            field.Equals(Pair.Instance(0)));
    }

    // A deconstruction's dups copy a whole load to field reads; a write to the local before one of the copies' reads keeps
    // the local whole, so each read takes the value loaded before the write, while with none between the reads take the
    // field locals.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADeconstructionsFieldReadsPastAWriteToItsLocalKeepItWhole(bool write)
    {
        var body = Body([Pair.Type, Int32], code =>
        {
            code.Store(0, Pair, 0, CilOperation.LoadInt32, 1).Store(0, Pair, 1, CilOperation.LoadInt32, 2)
                .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Duplicate).Op(CilOperation.LoadField, Field(Pair, 0))
                .Local(CilOperation.StoreLocal, 1);
            if (write)
            {
                code.Store(0, Pair, 1, CilOperation.LoadInt32, 5);
            }
            return code.Op(CilOperation.LoadField, Field(Pair, 1)).Local(CilOperation.LoadLocal, 1).Op(CilOperation.Add)
                .Read(0, Pair, 1).Op(CilOperation.Add).Return();
        });

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.Equal(write, rewritten.Instructions.Any(instruction => instruction is
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 0 } }));
        Assert.Equal(write, rewritten.Instructions.Any(instruction => instruction.Operation == CilOperation.Duplicate));
    }

    [Fact]
    public void AVectorFieldIsReadWholeAtItsWidthAndByItsLanes()
    {
        var vector4 = CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Numerics", "Vector4", isValueType: true);
        var vector2 = CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Numerics", "Vector2", isValueType: true);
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

    // `var kv = e.Current; ... kv.Value`, as a foreach over a Dictionary reads its KeyValuePair: the enumerator, a struct
    // holding a struct, stays whole as its address escapes (to its MoveNext), so kv reads the one field it needs from
    // the enumerator's memory and is stored nowhere.
    [Fact]
    public void AStructReadWholeOutOfAWholeNestReadsOnlyItsFieldFromTheNest()
    {
        var body = Body([Nest.Type, Pair.Type], code => code
            .Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.StoreArgument, 1)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.LoadField, Field(Nest, 0)).Local(CilOperation.StoreLocal, 1)
            .Read(1, Pair, 1).Return());

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.DoesNotContain(rewritten.Instructions, instruction => instruction is
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } &&
            rewritten.LocalSignatureTypes[local].Equals(Pair.Type));
        Assert.Contains(rewritten.Instructions, instruction => instruction is
        { Operation: CilOperation.LoadFieldAddress, Operand: CilOperand.FieldInstance { Value: var field } } &&
            field.Definition.Name == "P");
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

    // Of two struct arguments, only the one that splits is copied on entry; the other keeps its storage where it was.
    [Fact]
    public void OnlyAnArgumentThatSplitsIsCopiedOnEntry()
    {
        var signature = MethodSignatureModel.Create(Int32, Pair.Type, Pair.Type);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000003), new(Assembly, 0x02000100), "Run", true, signature, 1);
        var body = new CilMethodBody(method, 8, [], new CilBuilder()
            .Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(1))
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Other.Type))
            .Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)).Op(CilOperation.LoadField, Field(Pair, 0))
            .Return().Build());

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        // Argument 0's local, split into its two fields, and none for argument 1: the entry copy reads argument 0 through
        // its address, and argument 1 is cleared through its own as before.
        Assert.Equal([CliValueKind.ValueType, CliValueKind.I4, CliValueKind.I4], rewritten.Locals);
        Assert.Equal([0, 1], rewritten.Instructions
            .Where(static instruction => instruction.Operation == CilOperation.LoadArgumentAddress)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value).Order());
    }

    // A call that runs the method's body takes the struct by its fields, also of a method .NET marks [Intrinsic]; one the compiler
    // expands in place reads the struct whole.
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void ACallsArgumentSplitsWhereTheCallRunsABody(bool marked, bool handled, bool splits)
    {
        var assembly = new AssemblyIdentity("fixture");
        var definition = new MethodDefinitionModel(new(assembly, 0x06000099), new(assembly, 0x02000099), "Take", true,
            new(CliTypeIdentity.Primitive("void", CliValueKind.Void), [Pair.Type]), 1)
        { IsIntrinsic = marked };
        var take = new MethodInstanceModel(definition, Other.Type, [], definition.Signature);
        var body = Body([Pair.Type], code => code.Store(0, Pair, 0, CilOperation.LoadInt32, 1)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Call, new CilOperand.MethodInstance(take))
            .Read(0, Pair, 0).Return());

        var rewritten = Replacer(handled ? new HandledCalls(take) : new HandledCalls(), new NullableTypeResolver()).Rewrite(body);

        Assert.Equal(splits, !ReferenceEquals(body, rewritten));
    }

    [Fact]
    public void RejectsMissingHandledCalls()
    {
        var program = new Program([Pair]);
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var validator = Validator(program);

        Assert.Throws<ArgumentNullException>(() => new StructLocalScalarReplacer(graphs, validator,
            new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new StructSplitShapes(program, program), program, new NullableTypeResolver(),
            new VectorLaneFields(program, program), new StructLocalJoinFinder(), new StructJoinSplitConstraint(),
            new NetWasm.Compiler.Analysis.StackDepthFitter(graphs, validator),
            new ByReferenceAddressHolders(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new NetWasm.Compiler.Analysis.StackValueOriginAnalysis(), null!, enabled: true));
    }

    [Fact]
    public void RejectsAMissingNullableResolver()
    {
        var program = new Program([Pair]);
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var validator = Validator(program);

        Assert.Throws<ArgumentNullException>(() => new StructLocalScalarReplacer(graphs, validator,
            new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new StructSplitShapes(program, program), program, null!,
            new VectorLaneFields(program, program), new StructLocalJoinFinder(), new StructJoinSplitConstraint(),
            new NetWasm.Compiler.Analysis.StackDepthFitter(graphs, validator),
            new ByReferenceAddressHolders(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new NetWasm.Compiler.Analysis.StackValueOriginAnalysis(), new HandledCalls(), enabled: true));
    }

    [Fact]
    public void RejectsMissingSplitShapes()
    {
        var program = new Program([Pair]);
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var validator = Validator(program);

        Assert.Throws<ArgumentNullException>(() => new StructLocalScalarReplacer(graphs, validator,
            new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            null!, program, new NullableTypeResolver(),
            new VectorLaneFields(program, program), new StructLocalJoinFinder(), new StructJoinSplitConstraint(),
            new NetWasm.Compiler.Analysis.StackDepthFitter(graphs, validator),
            new ByReferenceAddressHolders(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new NetWasm.Compiler.Analysis.StackValueOriginAnalysis(), new HandledCalls(), enabled: true));
    }

    [Fact]
    public void RejectsAMissingOriginAnalysis()
    {
        var program = new Program([Pair]);
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var validator = Validator(program);

        Assert.Throws<ArgumentNullException>(() => new StructLocalScalarReplacer(graphs, validator,
            new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new StructSplitShapes(program, program), program, new NullableTypeResolver(),
            new VectorLaneFields(program, program), new StructLocalJoinFinder(), new StructJoinSplitConstraint(),
            new NetWasm.Compiler.Analysis.StackDepthFitter(graphs, validator),
            new ByReferenceAddressHolders(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())), null!, new HandledCalls(), enabled: true));
    }

    // A whole value loaded before a join and read past it is the value the load saw, not the field's local, which the arm
    // between writes: only an address is followed across a join.
    [Fact]
    public void AValueLoadedBeforeAJoinIsNotReadAsItsFieldPastIt()
    {
        var body = Body([Pair.Type], code => code
            .Store(0, Pair, 0, CilOperation.LoadInt32, 1).Store(0, Pair, 1, CilOperation.LoadInt32, 2)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "join")
            .Store(0, Pair, 0, CilOperation.LoadInt32, 5)
            .Label("join").Op(CilOperation.LoadField, Field(Pair, 0)).Return());

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.Contains(rewritten.Instructions, static instruction => instruction is
        { Operation: CilOperation.LoadField, Operand: CilOperand.FieldInstance { Value: var field } } &&
            field.Definition.Name == "A");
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

    // A struct's unbox.any stored into a local that splits reads each field the local's reads need out of the box,
    // through the box's address (unbox), not through a copy of the value.
    [Fact]
    public void AStructUnboxedIntoALocalThatSplitsReadsItsFieldsFromTheBox()
    {
        var body = ObjectBody([Pair.Type], code => code.Unboxed(0).Read(0, Pair, 0).Read(0, Pair, 1).Op(CilOperation.Add).Return());

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.DoesNotContain(rewritten.Instructions, static instruction => instruction.Operation is
            CilOperation.UnboxAny or CilOperation.LoadLocalAddress);
        Assert.Single(rewritten.Instructions, static instruction => instruction is
        { Operation: CilOperation.Unbox, Operand: CilOperand.TypeIdentity { Value: var type } } && type.Equals(Pair.Type));
        Assert.Equal(2, rewritten.Instructions.Count(static instruction => instruction.Operation == CilOperation.LoadField));
    }

    // With none of its fields read, the box is still checked (unbox throws for null and for another type) and its
    // address dropped.
    [Fact]
    public void AStructUnboxedIntoALocalNeverReadStillChecksTheBox()
    {
        var body = ObjectBody([Pair.Type], code => code.Unboxed(0).Op(CilOperation.LoadInt32, 0).Return());

        var rewritten = Replacer().Rewrite(body);

        Validate(rewritten);
        Assert.Contains(rewritten.Instructions, static instruction => instruction.Operation is
            CilOperation.Unbox or CilOperation.UnboxAny);
    }

    // A Nullable<T>'s box holds a T, so its unbox.any is no read of the local's value from memory: the local stays whole.
    [Fact]
    public void ANullableUnboxIsNotReadFromTheBox()
    {
        var body = ObjectBody([Pair.Type], code => code.Unboxed(0).Read(0, Pair, 0).Return());

        var rewritten = Replacer(new AsNullable(Pair.Type)).Rewrite(body);

        Assert.Same(body, rewritten);
    }

    private static StructLocalScalarReplacer Replacer(params Struct[] structs) => Replacer(new NullableTypeResolver(), structs);

    private static StructLocalScalarReplacer Replacer(INullableTypeResolver nullableTypes, params Struct[] structs) =>
        Replacer(new HandledCalls(), nullableTypes, structs);

    private static StructLocalScalarReplacer Replacer(HandledCalls handled, INullableTypeResolver nullableTypes, params Struct[] structs)
    {
        var program = new Program([Pair, Other, Mixed, Sized, Span, Holder, Statics, Nest, .. structs]);
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var validator = Validator(program);
        return new(graphs, validator,
            new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new StructSplitShapes(program, program), program, nullableTypes,
            new VectorLaneFields(program, program), new StructLocalJoinFinder(), new StructJoinSplitConstraint(),
            new NetWasm.Compiler.Analysis.StackDepthFitter(graphs, validator),
            new ByReferenceAddressHolders(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new NetWasm.Compiler.Analysis.StackValueOriginAnalysis(), handled, enabled: true);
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

    // static int Run(object boxed): the code, with these locals.
    private static CilMethodBody ObjectBody(CliTypeIdentity[] locals, Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000004), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(Int32, Object), 1);
        return new(method, 8, [.. locals.Select(local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    // Resolves the one type as a Nullable<int>.
    private sealed class AsNullable(CliTypeIdentity nullable) : INullableTypeResolver
    {
        public CliTypeIdentity? Resolve(CliTypeIdentity type) => type.Equals(nullable) ? Int32 : null;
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

    private sealed class HandledCalls(params MethodInstanceModel[] handled) : NetWasm.Compiler.Analysis.ICompilerHandledCallClassifier
    {
        public bool Handles(MethodInstanceModel method) => handled.Contains(method);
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

        // local = (Pair)boxed.
        public CilBuilder Unboxed(int local) => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.UnboxAny, new CilOperand.TypeIdentity(StructLocalScalarReplacerTests.Pair.Type))
            .Local(CilOperation.StoreLocal, local);

        // local = elements[0].
        public CilBuilder Element(int local) => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 0)
            .Op(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(StructLocalScalarReplacerTests.Pair.Type))
            .Local(CilOperation.StoreLocal, local);

        // The local's address read as another struct, which keeps it whole.
        public CilBuilder Escape(int local) => code.Local(CilOperation.LoadLocalAddress, local)
            .Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(StructLocalScalarReplacerTests.Other.Type));
    }
}
