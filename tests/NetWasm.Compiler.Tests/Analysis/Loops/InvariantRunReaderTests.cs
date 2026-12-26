// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;
using Code = (CilOperation Operation, CilOperand Operand);

// The reader asked about the last of the test's instructions in the read hoister's fixture loop, with the stack the
// test gives: the test starts at 2, after any body. A run is shown as its first and last instruction and its type
// (Holder, Object for another reference, else its stack kind).
public sealed class InvariantRunReaderTests
{
    private static readonly CliTypeIdentity F8 = CliTypeIdentity.FromStackKind(CliValueKind.F8);
    private static readonly CliTypeIdentity Native = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Row = CliTypeIdentity.SzArray(I4);
    private static readonly CliTypeIdentity Rows = CliTypeIdentity.SzArray(Row);
    private static readonly CliTypeIdentity Objects = CliTypeIdentity.SzArray(Object);
    private static readonly CliTypeIdentity OpenRows = CliTypeIdentity.SzArray(OpenList);
    private static readonly Code ReadDouble = Field(CilOperation.LoadField, 10, "real8", F8);
    private static readonly Code ReadBox = Field(CilOperation.LoadField, 7, "box", Pair);
    private static readonly Code ReadStatic = Field(CilOperation.LoadStaticField, 13, "staticCount", I4, isStatic: true);
    private static readonly Code ReadStaticBox = Field(CilOperation.LoadStaticField, 11, "staticBox", Pair, isStatic: true);
    private static readonly Code ReadStaticOpen = Field(CilOperation.LoadStaticField, 12, "staticOpen", OpenList, isStatic: true);
    private static readonly FieldDefinitionModel Laid = new(new(Fixture, 0x04000013), HolderKey, "laid", CliValueKind.I4, false)
    {
        SignatureType = I4,
        ExplicitOffset = 0,
    };
    private static readonly FieldDefinitionModel Named = new(new(Fixture, 0x04000014), HolderKey, "named", CliValueKind.I4, false)
    {
        SignatureType = I4,
    };
    private static readonly InvariantRunReader Reader = Create();

    // Each constant is a leaf of its number type; null is a leaf of no type.
    [Theory]
    [InlineData("int", "2-2 I4")]
    [InlineData("long", "2-2 I8")]
    [InlineData("float", "2-2 F4")]
    [InlineData("double", "2-2 F8")]
    [InlineData("null", "2-2 ")]
    public void AConstantIsALeafOfItsType(string shape, string run)
    {
        Code constant = shape switch
        {
            "int" => Int(1),
            "long" => (CilOperation.LoadInt64, new CilOperand.ConstantI8(1)),
            "float" => (CilOperation.LoadFloat32, new CilOperand.ConstantF4(1)),
            "double" => (CilOperation.LoadFloat64, new CilOperand.ConstantF8(1)),
            _ => Op(CilOperation.LoadNull),
        };

        var leaf = Read([constant], []);

        Assert.Equal(run, Show(leaf));
        Assert.Equal((1, false, false, true), (leaf!.Height, leaf.Worth, leaf.ReadsFields, leaf.Typed));
    }

    // A slot is a leaf of what it is declared as, unless the loop writes it.
    [Fact]
    public void ASlotIsALeafUnlessTheLoopWritesIt()
    {
        var effects = new LoopReadEffects();
        effects.WrittenSlots.Add((true, 1));

        Assert.Equal("2-2 I4", Show(Read([Arg(1)], [])));
        Assert.Null(Read([Arg(1)], [], effects: effects));
        Assert.Equal("2-2 Holder", Show(Read([Local(CilOperation.LoadLocal, 0)], [], locals: [Holder])));
        Assert.Equal("2-2 ", Show(Read([Local(CilOperation.LoadLocal, 0)], [])));
    }

    // A static read is a run of its own, which may run its type's initializer: unless the loop changes every field or
    // the static, reads it volatile, takes its address, or its value is no number or reference a local can hold.
    [Theory]
    [InlineData("static", "2-2 I4")]
    [InlineData("everything", "")]
    [InlineData("volatile", "")]
    [InlineData("stored", "")]
    [InlineData("addressed", "")]
    [InlineData("value type", "")]
    [InlineData("open generic", "")]
    [InlineData("no field", "")]
    public void AStaticReadIsARunUnlessTheLoopMayChangeIt(string shape, string run)
    {
        var effects = new LoopReadEffects { ChangesEveryField = shape == "everything" };
        if (shape == "stored") effects.StoredFields.Add(new EntityKey(Fixture, 0x04000006));
        Code[] test = shape switch
        {
            "volatile" => [Op(CilOperation.Volatile), ReadShared],
            "value type" => [ReadStaticBox],
            "open generic" => [ReadStaticOpen],
            "no field" => [(CilOperation.LoadStaticField, new CilOperand.Entity(Laid.Key))],
            _ => [ReadShared],
        };
        Code[] body = shape == "addressed" ? [(CilOperation.LoadStaticFieldAddress, ReadShared.Operand), Op(CilOperation.Pop)] : [];

        var read = Read(test, [], effects: effects, body: body);

        Assert.Equal(run, Show(read));
        if (read is null) return;
        Assert.True(read.Statics.SetEquals([Holder.CanonicalName]));
        Assert.Empty(read.Receivers);
        Assert.Equal((1, true, true, true), (read.Height, read.Worth, read.ReadsFields, read.Typed));
    }

    // A field read is a run of its slot's load just below it: unless the loop may change the field, the value below is
    // no slot's leaf right before the read, or the field's value is no number or reference a local can hold.
    [Theory]
    [InlineData("field", "2-3 I4")]
    [InlineData("wide", "2-3 I8")]
    [InlineData("real", "2-3 F4")]
    [InlineData("double", "2-3 F8")]
    [InlineData("reference", "2-3 Object")]
    [InlineData("everything", "")]
    [InlineData("unknown value", "")]
    [InlineData("of a run", "")]
    [InlineData("nop between", "")]
    [InlineData("of a constant", "")]
    [InlineData("no field", "")]
    [InlineData("stored", "")]
    [InlineData("addressed", "")]
    [InlineData("open generic", "")]
    [InlineData("value type", "")]
    public void AFieldReadIsARunUnlessTheLoopMayChangeIt(string shape, string run)
    {
        var effects = new LoopReadEffects { ChangesEveryField = shape == "everything" };
        if (shape == "stored") effects.StoredFields.Add(new EntityKey(Fixture, 0x04000001));
        Code[] test = shape switch
        {
            "wide" => [Arg(0), ReadWide],
            "real" => [Arg(0), ReadReal],
            "double" => [Arg(0), ReadDouble],
            "reference" => [Arg(0), ReadItem],
            "of a run" => [Arg(0), ReadItem, ReadCount],
            "nop between" => [Arg(0), Op(CilOperation.Nop), ReadCount],
            "of a constant" => [Op(CilOperation.LoadNull), ReadCount],
            "no field" => [Arg(0), (CilOperation.LoadField, new CilOperand.Entity(Laid.Key))],
            "open generic" => [Arg(0), ReadOpen],
            "value type" => [Arg(0), ReadBox],
            _ => [Arg(0), ReadCount],
        };
        Code[] body = shape == "addressed" ? [Arg(0), (CilOperation.LoadFieldAddress, ReadCount.Operand), Op(CilOperation.Pop)] : [];
        var start = 2 + body.Length;
        InvariantRun? below = shape switch
        {
            "unknown value" => null,
            "of a run" => Run(start, start + 1, Object),
            "of a constant" => InvariantRun.Leaf(start, null),
            _ => InvariantRun.Leaf(start, Holder),
        };

        var read = Read(test, [below], 1, effects, body);

        Assert.Equal(run, Show(read)?.Replace($"{start}-", "2-").Replace($"-{start + 1} ", "-3 "));
        if (read is null) return;
        Assert.True(read.Receivers.SetEquals([(true, 0)]));
        Assert.Empty(read.Statics);
        Assert.Equal((1, true, true, true), (read.Height, read.Worth, read.ReadsFields, read.Typed));
    }

    // A store through a pointer may change an object's field and a static, unless it writes what neither holds or spares
    // the slot's fields; a store to a place the method names changes neither.
    [Theory]
    [InlineData("Object", "Values", false, false, false)]
    [InlineData("Object", "Either", false, false, false)]
    [InlineData("Object", "References", false, true, true)]
    [InlineData("Object", "Values", true, true, false)]
    [InlineData("Pointed", "Either", false, true, true)]
    public void AFieldAnotherStoreMayOverwriteIsNoRun(string from, string stored, bool spared, bool field, bool @static)
    {
        var overwrite = new FieldOverwrite(Enum.Parse<FieldContainer>(from), Enum.Parse<FieldStorage>(stored))
        {
            Spared = spared ? new FieldOwner((true, 0), HolderKey) : null,
        };
        var effects = new LoopReadEffects { Overwrites = { [(overwrite.From, overwrite.Stored)] = overwrite } };

        Assert.Equal(field ? "2-3 I4" : "", Show(Read([Arg(0), ReadCount], [InvariantRun.Leaf(2, Holder)], 1, effects)));
        Assert.Equal(@static, Read([ReadStatic], [], 0, effects) is not null);
    }

    // A value-type slot holds its fields, so it is no receiver; a slot of no declared type gives an untyped read; a byref
    // slot declared as the field's type is typed by its element; a field named by its key has its definition's declaring
    // type.
    [Fact]
    public void AReceiverIsTypedByWhatTheSlotIsDeclaredAs()
    {
        var pair = Read([Arg(4), ReadCount], [InvariantRun.Leaf(2, Pair)], 1)!;
        Assert.Empty(pair.Receivers);
        Assert.False(pair.Typed);

        var untyped = Read([Local(CilOperation.LoadLocal, 0), ReadCount], [InvariantRun.Leaf(2, null)], 1)!;
        Assert.True(untyped.Receivers.SetEquals([(false, 0)]));
        Assert.False(untyped.Typed);

        var byRef = Read([Local(CilOperation.LoadLocal, 0), ReadCount], [InvariantRun.Leaf(2, CliTypeIdentity.ManagedByReference(Holder))], 1)!;
        Assert.True(byRef.Typed);

        var other = Read([Arg(0), ReadCount], [InvariantRun.Leaf(2, Object)], 1)!;
        Assert.True(other.Receivers.SetEquals([(true, 0)]));
        Assert.False(other.Typed);

        var named = Read([Arg(0), (CilOperation.LoadField, new CilOperand.Entity(Named.Key))], [InvariantRun.Leaf(2, Holder)], 1)!;
        Assert.True(named.Typed);
    }

    // isinst of a reference tested against a reference type with no generic parameter in it is a run of that type.
    [Theory]
    [InlineData("isinst", "2-3 Holder")]
    [InlineData("value type", "")]
    [InlineData("generic", "")]
    [InlineData("no type", "")]
    [InlineData("of a value", "")]
    [InlineData("of untyped", "")]
    [InlineData("of unknown", "")]
    public void ATypeTestIsARunOfAReferenceAgainstAReferenceType(string shape, string run)
    {
        Code test = shape switch
        {
            "value type" => Test(Pair),
            "generic" => Test(OpenList),
            "no type" => (CilOperation.IsInstance, new CilOperand.Entity(HolderKey)),
            _ => Test(Holder),
        };
        InvariantRun? tested = shape switch
        {
            "of a value" => InvariantRun.Leaf(2, Pair),
            "of untyped" => InvariantRun.Leaf(2, null),
            "of unknown" => null,
            _ => InvariantRun.Leaf(2, Object),
        };

        var read = Read([Arg(0), test], [tested], 1);

        Assert.Equal(run, Show(read));
        if (read is not null) Assert.True(read.Worth);
    }

    // Each comparison gives an int and is not worth moving alone.
    [Theory]
    [InlineData(CilOperation.CompareEqual)]
    [InlineData(CilOperation.CompareGreaterThanSigned)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned)]
    [InlineData(CilOperation.CompareLessThanSigned)]
    [InlineData(CilOperation.CompareLessThanUnsigned)]
    public void AComparisonIsAnIntRun(CilOperation operation)
    {
        var read = Read([Int(1), Int(2), Op(operation)], [InvariantRun.Leaf(2, F8), InvariantRun.Leaf(3, F8)], 2)!;

        Assert.Equal("2-4 I4", Show(read));
        Assert.False(read.Worth);
    }

    // Integer arithmetic keeps its operands' one integer kind; a float, a mix of kinds or an untyped operand is none.
    [Theory]
    [InlineData(CilOperation.Add, "i4 i4", "2-4 I4")]
    [InlineData(CilOperation.Subtract, "i8 i8", "2-4 I8")]
    [InlineData(CilOperation.Multiply, "i4 i4", "2-4 I4")]
    [InlineData(CilOperation.BitwiseAnd, "i4 i4", "2-4 I4")]
    [InlineData(CilOperation.BitwiseOr, "i4 i4", "2-4 I4")]
    [InlineData(CilOperation.BitwiseXor, "i4 i4", "2-4 I4")]
    [InlineData(CilOperation.Negate, "i8", "2-3 I8")]
    [InlineData(CilOperation.OnesComplement, "i4", "2-3 I4")]
    [InlineData(CilOperation.Add, "i4 i8", "")]
    [InlineData(CilOperation.Add, "f4 f4", "")]
    [InlineData(CilOperation.Add, "none i4", "")]
    [InlineData(CilOperation.Add, "i4 none", "")]
    [InlineData(CilOperation.Divide, "i4 i4", "")]
    public void IntegerArithmeticKeepsOneIntegerKind(CilOperation operation, string operands, string run) =>
        Assert.Equal(run, Show(ReadOperation(operation, operands)));

    // A shift keeps its value's integer kind when it shifts by an int.
    [Theory]
    [InlineData(CilOperation.ShiftLeft, "i4 i4", "2-4 I4")]
    [InlineData(CilOperation.ShiftRightSigned, "i8 i4", "2-4 I8")]
    [InlineData(CilOperation.ShiftRightUnsigned, "i4 i4", "2-4 I4")]
    [InlineData(CilOperation.ShiftLeft, "i4 i8", "")]
    [InlineData(CilOperation.ShiftLeft, "i4 none", "")]
    [InlineData(CilOperation.ShiftLeft, "f4 i4", "")]
    public void AShiftByAnIntKeepsItsValuesKind(CilOperation operation, string operands, string run) =>
        Assert.Equal(run, Show(ReadOperation(operation, operands)));

    // An integer conversion of an integer gives the converted kind.
    [Theory]
    [InlineData(CilOperation.ConvertInt32, "i8", "2-3 I4")]
    [InlineData(CilOperation.ConvertInt32Unsigned, "i4", "2-3 I4")]
    [InlineData(CilOperation.ConvertInt64, "i4", "2-3 I8")]
    [InlineData(CilOperation.ConvertInt64Unsigned, "i8", "2-3 I8")]
    [InlineData(CilOperation.ConvertInt32, "f4", "")]
    [InlineData(CilOperation.ConvertInt64, "f4", "")]
    public void AnIntegerConversionOfAnIntegerIsARun(CilOperation operation, string operands, string run) =>
        Assert.Equal(run, Show(ReadOperation(operation, operands)));

    // rows[i]: the reference an element holds, at an int or native index, is a run of the element's type that reads an
    // element, two values deep. ldelem names the element type; ldelem.ref takes the array's. A number element, an element
    // of a rectangular array or of one whose type is not known, an index of another kind or of no known type, or a
    // reference whose type is open is none, and none is where the loop may store a reference to an element.
    [Theory]
    [InlineData("ldelem.ref", "2-4 Object")]
    [InlineData("ldelem of a reference", "2-4 Object")]
    [InlineData("native index", "2-4 Object")]
    [InlineData("ldelem of a number", "")]
    [InlineData("untyped array", "")]
    [InlineData("rectangular", "")]
    [InlineData("long index", "")]
    [InlineData("untyped index", "")]
    [InlineData("open element", "")]
    [InlineData("stores elements", "")]
    public void AnElementReadIsAReferenceOfAKnownArrayAtAnIntegerIndex(string shape, string run)
    {
        Code read = shape switch
        {
            "ldelem of a reference" => (CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Object)),
            "ldelem of a number" => (CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(I4)),
            _ => Op(CilOperation.LoadArrayElementReference),
        };
        var array = shape switch
        {
            "ldelem of a reference" => Objects,
            "ldelem of a number" => Row,
            "untyped array" => null,
            "rectangular" => CliTypeIdentity.Array(Row, 2),
            "open element" => OpenRows,
            _ => Rows,
        };
        var index = shape switch
        {
            "native index" => Native,
            "long index" => I8,
            "untyped index" => null,
            _ => I4,
        };

        var element = Read([Local(CilOperation.LoadLocal, 0), Arg(1), read], [InvariantRun.Leaf(2, array), InvariantRun.Leaf(3, index)], 2,
            new LoopReadEffects { ChangesReferenceElements = shape == "stores elements" });

        Assert.Equal(run, Show(element));
        if (element is null) return;
        Assert.Equal((2, true, false, true), (element.Height, element.Worth, element.ReadsFields, element.ReadsElements));
        if (shape == "ldelem.ref") Assert.Equal(Row, element.Type);
    }

    // An operation's operands must each be a run, one right after the other with only nops between them and the
    // operation.
    [Theory]
    [InlineData("adjacent", "2-4 I4")]
    [InlineData("nop between", "2-5 I4")]
    [InlineData("unknown operand", "")]
    [InlineData("gap between operands", "")]
    [InlineData("gap before the operation", "")]
    public void AnOperationTakesAdjacentRuns(string shape, string run)
    {
        Code[] test = shape switch
        {
            "nop between" => [Int(1), Op(CilOperation.Nop), Int(2), Op(CilOperation.Add)],
            "gap between operands" => [Int(1), Int(9), Int(2), Op(CilOperation.Add)],
            "gap before the operation" => [Int(1), Int(2), Int(9), Op(CilOperation.Add)],
            _ => [Int(1), Int(2), Op(CilOperation.Add)],
        };
        var second = shape is "nop between" or "gap between operands" ? 4 : 3;
        InvariantRun? right = shape == "unknown operand" ? null : InvariantRun.Leaf(second, I4);

        Assert.Equal(run, Show(Read(test, [InvariantRun.Leaf(2, I4), right], 2)));
    }

    // An operation's run reads what its operands read, may run what they may, is worth moving if one is, typed if all are,
    // and needs the deepest stack its operands need where they sit; below it stays the rest of the stack.
    [Fact]
    public void AnOperationCombinesItsOperands()
    {
        var below = InvariantRun.Leaf(1, I4);
        var left = Run(2, 3, I4) with { Statics = [Holder.CanonicalName], Typed = false };
        var right = Run(4, 6, I4) with { Height = 2, Receivers = [(false, 0)], Worth = false, ReadsFields = false, ReadsElements = true };
        Code[] test = [Arg(0), ReadCount, Int(1), Int(2), Op(CilOperation.Add), Op(CilOperation.Add)];

        var sum = Read(test, [below, left, right], 2)!;

        Assert.Equal("2-7 I4", Show(sum));
        Assert.Equal([left, right], sum.Operands);
        Assert.True(sum.Statics.SetEquals([Holder.CanonicalName]));
        Assert.True(sum.Receivers.SetEquals([(false, 0)]));
        Assert.Equal((3, true, true, false, true), (sum.Height, sum.Worth, sum.ReadsFields, sum.Typed, sum.ReadsElements));
    }

    // An instruction no rule reads, such as a pop, ends no run.
    [Fact]
    public void AnotherInstructionIsNoRun() =>
        Assert.Null(Read([Int(1), Op(CilOperation.Pop)], [InvariantRun.Leaf(2, I4)], 1));

    [Fact]
    public void RejectsMissingInput()
    {
        var facts = new Facts();
        var method = Method(Loop([Int(1)]).Body);
        Assert.Throws<ArgumentNullException>(() => new InvariantRunReader(null!, new FieldStorageClassifier(), facts, facts));
        Assert.Throws<ArgumentNullException>(() => new InvariantRunReader(FieldStoreFixtures.Containers(facts, facts), new FieldStorageClassifier(), null!, facts));
        Assert.Throws<ArgumentNullException>(() => new InvariantRunReader(FieldStoreFixtures.Containers(facts, facts), new FieldStorageClassifier(), facts, null!));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(null!, 2, [], 0, new LoopReadEffects()));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(method, 2, null!, 0, new LoopReadEffects()));
        Assert.Throws<ArgumentNullException>(() => Reader.Read(method, 2, [], 0, null!));
    }

    // The test's last instruction read with the given stack, the test after the body.
    private static InvariantRun? Read(Code[] test, InvariantRun?[] stack, int pops = 0, LoopReadEffects? effects = null,
        Code[]? body = null, CliTypeIdentity[]? locals = null)
    {
        body ??= [];
        var method = Method(Loop(test, body, locals: locals).Body);
        return Reader.Read(method, 2 + body.Length + test.Length - 1, [.. stack], pops, effects ?? new LoopReadEffects());
    }

    // The operation over leaves of the given kinds ("i4", "i8", "f4", or "none" for no type), each pushed by a constant.
    private static InvariantRun? ReadOperation(CilOperation operation, string operands)
    {
        var kinds = operands.Split(' ');
        Code[] test = [.. kinds.Select(static _ => Int(0)), Op(operation)];
        var stack = kinds.Select(static (kind, position) => InvariantRun.Leaf(2 + position, kind switch
        {
            "i4" => I4,
            "i8" => I8,
            "f4" => F4,
            _ => null,
        }));
        return Read(test, [.. stack], kinds.Length);
    }

    private static InvariantRun Run(int start, int end, CliTypeIdentity type) =>
        new(start, end, type, [], [], Height: 1, Worth: true, ReadsFields: true, Typed: true);

    private static string? Show(InvariantRun? run) => run is null
        ? ""
        : $"{run.Start}-{run.End} " + (run.Type == Holder ? "Holder" : run.Type?.StackKind == CliValueKind.ManagedReference ? "Object"
            : run.Type?.StackKind.ToString());

    private static InvariantRunReader Create()
    {
        var facts = new Facts(Laid, Named);
        return new(FieldStoreFixtures.Containers(facts, facts), new FieldStorageClassifier(), facts, facts);
    }
}
