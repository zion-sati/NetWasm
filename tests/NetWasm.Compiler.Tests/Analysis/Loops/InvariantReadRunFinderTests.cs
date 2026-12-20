// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;
using Code = (CilOperation Operation, CilOperand Operand);

// The runs the loop `br test; nop; body; test; pop; ldarg.1; brtrue 1; ret` consumes, with hand-built loop effects.
// With no body the test starts at instruction 2. A run is shown as its first and last instruction.
public sealed class InvariantReadRunFinderTests
{
    private static readonly CliTypeIdentity F8 = CliTypeIdentity.FromStackKind(CliValueKind.F8);
    private static readonly CliTypeIdentity Row = CliTypeIdentity.SzArray(I4);
    private static readonly CliTypeIdentity Rows = CliTypeIdentity.SzArray(Row);
    private static readonly CliTypeIdentity Cube = CliTypeIdentity.SzArray(Rows);
    private static readonly CliTypeIdentity Objects = CliTypeIdentity.SzArray(Object);
    private static readonly CliTypeIdentity OpenRows = CliTypeIdentity.SzArray(OpenList);
    private static readonly Code ReadDouble = Field(CilOperation.LoadField, 10, "real8", F8);
    private static readonly Code ReadBox = Field(CilOperation.LoadField, 7, "box", Pair);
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

    // h.count, popped by the loop: a field read of a slot declared as the field's type.
    [Fact]
    public void AFieldReadTheLoopConsumesIsACandidate()
    {
        var run = Assert.Single(Find([Arg(0), ReadCount])!);

        Assert.Equal((2, 3), (run.Start, run.End));
        Assert.Equal(I4, run.Type);
        Assert.True(run.Receivers.SetEquals([(true, 0)]));
        Assert.Empty(run.Statics);
        Assert.Equal((1, true, true, true), (run.Height, run.Worth, run.ReadsFields, run.Typed));
    }

    [Fact]
    public void AValueOfConstantsAloneIsNoCandidate() => Assert.Empty(Find([Int(1)])!);

    // Each constant leaf has its number type; a float's sum is no integer operation, so the read moves alone.
    [Theory]
    [InlineData("long", "2-5 I8")]
    [InlineData("float", "2-3 F4")]
    [InlineData("double", "2-5 I4")]
    [InlineData("null", "2-5 I4")]
    public void AConstantIsALeafOfItsType(string shape, string runs)
    {
        Code[] test = shape switch
        {
            "long" => [Arg(0), ReadWide, (CilOperation.LoadInt64, new CilOperand.ConstantI8(1)), Op(CilOperation.Add)],
            "float" => [Arg(0), ReadReal, (CilOperation.LoadFloat32, new CilOperand.ConstantF4(1)), Op(CilOperation.Add)],
            "double" => [(CilOperation.LoadFloat64, new CilOperand.ConstantF8(1)), Arg(0), ReadDouble, Op(CilOperation.CompareEqual)],
            _ => [Op(CilOperation.LoadNull), Arg(0), ReadItem, Op(CilOperation.CompareEqual)],
        };

        Assert.Equal(runs, Show(Find(test)));
    }

    // A slot the loop writes is no leaf; a slot the body gives no type is one, so its field's read is not typed.
    [Fact]
    public void ASlotTheLoopWritesIsNoLeaf()
    {
        var effects = new LoopReadEffects();
        effects.WrittenSlots.Add((true, 0));
        Assert.Empty(Find([Arg(0), ReadCount], effects: effects)!);

        var untyped = Assert.Single(Find([Local(CilOperation.LoadLocal, 0), ReadCount])!);
        Assert.False(untyped.Typed);
        Assert.True(untyped.Receivers.SetEquals([(false, 0)]));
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
    public void AStaticReadIsARunUnlessTheLoopMayChangeIt(string shape, string runs)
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

        var found = Find(test, body, effects);

        Assert.Equal(runs, Show(found).Replace($"{2 + body.Length}-", "2-"));
        if (runs != "") Assert.True(Assert.Single(found!).Statics.SetEquals([Holder.CanonicalName]));
    }

    // A field read is a run of its slot's load just below it, unless the loop may change the field.
    [Theory]
    [InlineData("everything", "")]
    [InlineData("of a run", "2-3 Object")]
    [InlineData("nop between", "")]
    [InlineData("of a constant", "")]
    [InlineData("no field", "")]
    [InlineData("stored", "")]
    [InlineData("addressed", "")]
    [InlineData("open generic", "")]
    [InlineData("value type", "")]
    [InlineData("double", "2-3 F8")]
    public void AFieldReadIsARunUnlessTheLoopMayChangeIt(string shape, string runs)
    {
        var effects = new LoopReadEffects { ChangesEveryField = shape == "everything" };
        if (shape == "stored") effects.StoredFields.Add(new EntityKey(Fixture, 0x04000001));
        Code[] test = shape switch
        {
            "of a run" => [Arg(0), ReadItem, ReadCount],
            "nop between" => [Arg(0), Op(CilOperation.Nop), ReadCount],
            "of a constant" => [Op(CilOperation.LoadNull), ReadCount],
            "no field" => [Arg(0), (CilOperation.LoadField, new CilOperand.Entity(Laid.Key))],
            "open generic" => [Arg(0), ReadOpen],
            "value type" => [Arg(0), ReadBox],
            "double" => [Arg(0), ReadDouble],
            _ => [Arg(0), ReadCount],
        };
        Code[] body = shape == "addressed" ? [Arg(0), (CilOperation.LoadFieldAddress, ReadCount.Operand), Op(CilOperation.Pop)] : [];

        Assert.Equal(runs, Show(Find(test, body, effects)).Replace($"{2 + body.Length}-", "2-"));
    }

    // A store of a whole value may change, through a pointer, every slot's field of its first kind and later ones: a
    // class's field is the first kind.
    [Fact]
    public void AFieldAWholeValueStoreMayOverwriteIsNoRun()
    {
        var objects = new LoopReadEffects { Overwritten = FieldContainer.Object };
        Assert.Empty(Find([Arg(0), ReadCount], effects: objects)!);

        var structs = new LoopReadEffects { Overwritten = FieldContainer.Struct };
        Assert.Equal("2-3 I4", Show(Find([Arg(0), ReadCount], effects: structs)));
    }

    // A value-type slot holds its fields, so it is no receiver; a byref local declared as the field's type is typed by
    // its element; a field named by its key has its definition's declaring type.
    [Fact]
    public void AReceiverIsTypedByWhatTheSlotIsDeclaredAs()
    {
        var pair = Assert.Single(Find([Arg(4), ReadCount])!);
        Assert.Empty(pair.Receivers);
        Assert.False(pair.Typed);

        var byRef = Assert.Single(Find([Local(CilOperation.LoadLocal, 0), ReadCount], locals: [CliTypeIdentity.ManagedByReference(Holder)])!);
        Assert.True(byRef.Typed);

        var named = Assert.Single(Find([Arg(0), (CilOperation.LoadField, new CilOperand.Entity(Named.Key))])!);
        Assert.True(named.Typed);
    }

    // isinst of a reference tested against a reference type with no generic parameter in it is a run of that type.
    [Theory]
    [InlineData("isinst", "2-4 Holder")]
    [InlineData("value type", "2-3 Object")]
    [InlineData("generic", "2-3 Object")]
    [InlineData("no type", "2-3 Object")]
    [InlineData("of a value", "")]
    [InlineData("of untyped", "")]
    public void ATypeTestIsARunOfAReferenceAgainstAReferenceType(string shape, string runs)
    {
        Code[] test = shape switch
        {
            "value type" => [Arg(0), ReadItem, Test(Pair)],
            "generic" => [Arg(0), ReadItem, Test(OpenList)],
            "no type" => [Arg(0), ReadItem, (CilOperation.IsInstance, new CilOperand.Entity(HolderKey))],
            "of a value" => [Arg(4), Test(Holder)],
            "of untyped" => [Local(CilOperation.LoadLocal, 0), Test(Holder)],
            _ => [Arg(0), ReadItem, Test(Holder)],
        };

        Assert.Equal(runs, Show(Find(test)));
    }

    // Comparisons give an int; integer arithmetic, shifts by an int and integer conversions keep one kind; anything
    // else leaves the read to move alone.
    [Theory]
    [InlineData("compare", "2-5 I4")]
    [InlineData("add", "2-5 I4")]
    [InlineData("mixed", "2-3 I4")]
    [InlineData("untyped", "3-4 I4")]
    [InlineData("shift", "2-5 I4")]
    [InlineData("shift by long", "2-3 I4")]
    [InlineData("shift by untyped", "2-3 I4")]
    [InlineData("untyped right", "2-3 I4")]
    [InlineData("narrow", "2-4 I4")]
    [InlineData("narrow a float", "2-3 F4")]
    [InlineData("widen", "2-4 I8")]
    [InlineData("widen a float", "2-3 F4")]
    [InlineData("divide", "2-3 I4")]
    public void AnOperationIsARunWhenItCannotThrowAndKeepsOneIntegerKind(string shape, string runs)
    {
        Code[] test = shape switch
        {
            "compare" => [Arg(0), ReadCount, Int(3), Op(CilOperation.CompareLessThanSigned)],
            "add" => [Arg(0), ReadCount, Int(1), Op(CilOperation.Add)],
            "mixed" => [Arg(0), ReadCount, Arg(2), Op(CilOperation.Add)],
            "untyped" => [Local(CilOperation.LoadLocal, 0), Arg(0), ReadCount, Op(CilOperation.Add)],
            "shift" => [Arg(0), ReadCount, Int(2), Op(CilOperation.ShiftRightSigned)],
            "shift by long" => [Arg(0), ReadCount, Arg(2), Op(CilOperation.ShiftLeft)],
            "shift by untyped" => [Arg(0), ReadCount, Local(CilOperation.LoadLocal, 0), Op(CilOperation.ShiftLeft)],
            "untyped right" => [Arg(0), ReadCount, Local(CilOperation.LoadLocal, 0), Op(CilOperation.Add)],
            "narrow" => [Arg(0), ReadWide, Op(CilOperation.ConvertInt32)],
            "narrow a float" => [Arg(0), ReadReal, Op(CilOperation.ConvertInt32)],
            "widen" => [Arg(0), ReadCount, Op(CilOperation.ConvertInt64Unsigned)],
            "widen a float" => [Arg(0), ReadReal, Op(CilOperation.ConvertInt64)],
            _ => [Arg(0), ReadCount, Int(1), Op(CilOperation.Divide)],
        };

        Assert.Equal(runs, Show(Find(test)));
    }

    // An operation's operands must each be a run, one right after the other with only nops between them. Its run reads
    // what they read, may run what they may, and needs the deepest stack its operands need where they sit.
    [Fact]
    public void AnOperationCombinesAdjacentRuns()
    {
        var effects = new LoopReadEffects();
        effects.WrittenSlots.Add((true, 1));
        Assert.Equal("2-3 I4", Show(Find([Arg(0), ReadCount, Arg(1), Op(CilOperation.Add)], effects: effects)));
        Assert.Equal("2-3 I4", Show(Find([Arg(0), ReadCount, Arg(1), Arg(1), Op(CilOperation.Pop), Op(CilOperation.Add)])));
        Assert.Equal("2-6 I4", Show(Find([Arg(0), ReadCount, Op(CilOperation.Nop), Int(1), Op(CilOperation.Add)])));

        var nested = Assert.Single(Find([Arg(0), ReadCount, Int(1), Int(2), Op(CilOperation.Add), Op(CilOperation.Add)])!);
        Assert.Equal(3, nested.Height);

        var mixed = Assert.Single(Find([ReadShared, Local(CilOperation.LoadLocal, 0), ReadCount, Op(CilOperation.Add)])!);
        Assert.True(mixed.Statics.SetEquals([Holder.CanonicalName]));
        Assert.True(mixed.Receivers.SetEquals([(false, 0)]));
        Assert.Equal((true, true, false), (mixed.Worth, mixed.ReadsFields, mixed.Typed));
    }

    // The instructions that end a block take their operands: a branch nothing, a comparing branch two, a leave and an
    // endfinally the whole stack, a throw and an endfilter one, a rethrow nothing, a return its value if any.
    [Theory]
    [InlineData("branch")]
    [InlineData("compare and branch")]
    [InlineData("leave")]
    [InlineData("endfinally")]
    [InlineData("throw")]
    [InlineData("endfilter")]
    [InlineData("rethrow")]
    [InlineData("return")]
    [InlineData("return a value")]
    public void AnInstructionThatEndsABlockTakesItsOperands(string shape)
    {
        Code[] body = shape switch
        {
            "branch" => [Arg(0), ReadCount, To(CilOperation.Branch, 5), Op(CilOperation.Pop)],
            "compare and branch" => [Arg(0), ReadCount, Int(3), To(CilOperation.BranchIfGreaterThanOrEqualSigned, 6)],
            "leave" => [Arg(0), ReadCount, To(CilOperation.Leave, 5)],
            "endfinally" => [Arg(0), ReadCount, Op(CilOperation.EndFinally)],
            "throw" => [Arg(0), ReadCount, Op(CilOperation.Throw)],
            "endfilter" => [Arg(0), ReadCount, Op(CilOperation.EndFilter)],
            "rethrow" => [Arg(0), ReadCount, Op(CilOperation.Rethrow), Op(CilOperation.Pop)],
            "return" => [Arg(0), ReadCount, Op(CilOperation.Return), Op(CilOperation.Pop)],
            _ => [Arg(0), ReadCount, Op(CilOperation.Return)],
        };

        var found = Find([Int(0)], body, returns: shape == "return a value" ? I4 : null);

        Assert.Equal("2-3 I4", Show(found));
    }

    // A call no one resolves, or an instruction that takes more than the loop's own instructions pushed.
    [Fact]
    public void ALoopWithAnUnknownStackEffectHasNoRuns()
    {
        var unresolved = new MethodInstanceModel(
            new(new(Fixture, 0x06000002), HolderKey, "Unresolved", true, MethodSignatureModel.Create(CliValueKind.Void), 1),
            Holder, [], MethodSignatureModel.Create(CliValueKind.Void));
        Assert.Null(Find([Int(0)], [(CilOperation.Call, new CilOperand.MethodInstance(unresolved))]));
        Assert.Null(Find([Int(0)], [Op(CilOperation.Pop)]));
    }

    // h.count; brfalse L; L: + 1: a value pushed before a landing is a run of its own, and the one after it does not
    // join it.
    [Fact]
    public void AValuePushedBeforeALandingDoesNotJoinOnePushedAfterIt() =>
        Assert.Equal("2-3 I4", Show(Find([Arg(0), ReadCount, Arg(1), To(CilOperation.BranchIfFalse, 6), Int(1), Op(CilOperation.Add)])));

    // try { h.count; pop; leave } catch { pop; leave }: the handler begins with the exception alone on the stack.
    [Fact]
    public void ACatchHandlerBeginsWithTheExceptionOnTheStack()
    {
        Code[] body = [Arg(0), ReadCount, Op(CilOperation.Pop), To(CilOperation.Leave, 8), Op(CilOperation.Pop), To(CilOperation.Leave, 8)];

        var found = Find([Int(0)], body, regions: [new(CilExceptionRegionKind.Catch, 2, 4, 6, 2, HolderKey, null)]);

        Assert.Equal("2-3 I4", Show(found));
    }

    // A run an enclosing loop moved is one invariant value, read from its local: computing with it alone is not worth
    // moving, as it reads nothing.
    [Fact]
    public void ARunAnEnclosingLoopMovedIsAValueOfItsOwn()
    {
        Code[] test = [Arg(0), ReadCount, Int(1), Op(CilOperation.Add)];

        Assert.Equal("2-5 I4", Show(Find(test)));
        Assert.Empty(Find(test, claimed: new() { [2] = Moved(2, 3, I4) })!);
    }

    // rows[i] moved ahead of an enclosing loop, then [j] here: the read of the moved row is a run that takes it in.
    [Fact]
    public void AnElementReadOfAMovedRunIsARunThatTakesItIn()
    {
        Code[] test = [Local(CilOperation.LoadLocal, 0), Arg(1), Op(CilOperation.LoadArrayElementReference), Arg(1),
            Op(CilOperation.LoadArrayElementReference)];

        var run = Assert.Single(Find(test, claimed: new() { [2] = Moved(2, 4, Rows) }, locals: [Cube])!);

        Assert.Equal((2, 6, Row), (run.Start, run.End, run.Type));
        Assert.Equal((true, true, false), (run.Worth, run.ReadsElements, run.ReadsFields));
        Assert.Empty(run.Receivers);
    }

    // rows[i]: the reference an element holds, at an index the loop never changes, is a run of the element's type that
    // reads an element, two values deep; it has no receiver to find null, as no field read moves on what it shows.
    [Fact]
    public void AReferenceElementReadIsACandidate()
    {
        var run = Assert.Single(Find([Local(CilOperation.LoadLocal, 0), Arg(1), Op(CilOperation.LoadArrayElementReference)],
            locals: [Rows])!);

        Assert.Equal((2, 4, Row), (run.Start, run.End, run.Type));
        Assert.Equal((2, true, false, true), (run.Height, run.Worth, run.ReadsFields, run.ReadsElements));
        Assert.Empty(run.Receivers);
        Assert.Empty(run.Statics);
    }

    // ldelem names the element type; ldelem.ref takes the array's. A number element is no such read, nor is an element
    // of an array whose type is not known, at an index of another kind or of a type not known, or a reference whose type
    // is open.
    [Theory]
    [InlineData("ldelem of a reference", "2-4 Object")]
    [InlineData("ldelem of a number", "")]
    [InlineData("untyped array", "")]
    [InlineData("long index", "")]
    [InlineData("untyped index", "")]
    [InlineData("native index", "2-4 Object")]
    [InlineData("open element", "")]
    [InlineData("rectangular", "")]
    public void AnElementReadNeedsAReferenceOfAKnownArrayAtAnIntegerIndex(string shape, string runs)
    {
        Code[] test = shape switch
        {
            "ldelem of a reference" => [Local(CilOperation.LoadLocal, 0), Arg(1), (CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Object))],
            "ldelem of a number" => [Local(CilOperation.LoadLocal, 1), Arg(1), (CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(I4))],
            "untyped array" => [Op(CilOperation.LoadNull), Arg(1), Op(CilOperation.LoadArrayElementReference)],
            "long index" => [Local(CilOperation.LoadLocal, 0), Arg(2), Op(CilOperation.LoadArrayElementReference)],
            "untyped index" => [Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 5), Op(CilOperation.LoadArrayElementReference)],
            "native index" => [Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadLocal, 4), Op(CilOperation.LoadArrayElementReference)],
            "open element" => [Local(CilOperation.LoadLocal, 2), Arg(1), Op(CilOperation.LoadArrayElementReference)],
            _ => [Local(CilOperation.LoadLocal, 3), Arg(1), Op(CilOperation.LoadArrayElementReference)],
        };

        Assert.Equal(runs, Show(Find(test, locals: [Objects, Row, OpenRows, CliTypeIdentity.Array(Row, 2),
            CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)])));
    }

    // A loop that may store a reference to an element may change the row an element read finds.
    [Fact]
    public void AnElementReadIsNoCandidateWhereTheLoopMayStoreAReferenceToAnElement() =>
        Assert.Empty(Find([Local(CilOperation.LoadLocal, 0), Arg(1), Op(CilOperation.LoadArrayElementReference)],
            effects: new LoopReadEffects { ChangesReferenceElements = true }, locals: [Rows])!);

    // rows[i] + rows[i]'s operation: an element read inside a computation makes the whole run read an element.
    [Fact]
    public void AComputationOfAnElementReadReadsAnElement()
    {
        Code[] test = [Local(CilOperation.LoadLocal, 0), Arg(1), Op(CilOperation.LoadArrayElementReference), Op(CilOperation.LoadNull),
            Op(CilOperation.CompareEqual)];

        var run = Assert.Single(Find(test, locals: [Rows])!);

        Assert.Equal((2, 6, true), (run.Start, run.End, run.ReadsElements));
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var (body, loop) = Loop([Int(0)]);
        var finder = Finder();

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, loop, new(), []));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Method(body), loop, null!, []));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Method(body), loop, new(), null!));
    }

    // A run moved ahead of an enclosing loop.
    private static InvariantRun Moved(int start, int end, CliTypeIdentity type) =>
        new(start, end, type, [], [], Height: 1, Worth: true, ReadsFields: false, Typed: true) { ReadsElements = true };

    private static List<InvariantRun>? Find(Code[] test, Code[]? body = null, LoopReadEffects? effects = null,
        Dictionary<int, InvariantRun>? claimed = null, CliTypeIdentity? returns = null, CliTypeIdentity[]? locals = null,
        CilExceptionRegion[]? regions = null)
    {
        var (source, loop) = Loop(test, body, returns, locals, regions);
        return Finder().Find(Method(source), loop, effects ?? new LoopReadEffects(), claimed ?? []);
    }

    private static InvariantReadRunFinder Finder()
    {
        var facts = new Facts(Laid, Named);
        return new(new FieldContainers(facts, facts), facts, facts, new StackEffectResolver(new NoCalls()));
    }

    // Each run as "start-end type", the type as Holder, Object (any other reference) or its stack kind.
    private static string Show(List<InvariantRun>? runs) => string.Join("; ", runs!.Select(static run =>
        $"{run.Start}-{run.End} " + (run.Type == Holder ? "Holder" : run.Type?.StackKind == CliValueKind.ManagedReference ? "Object"
            : run.Type?.StackKind.ToString())));
}
