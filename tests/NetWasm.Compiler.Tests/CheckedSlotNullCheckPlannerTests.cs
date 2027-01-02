// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The planner over in-memory bodies (offset = index): what a null test, an earlier access or a stored non-null value
// proves, where the fact reaches, and the stores, finally handlers, joins and exposed slots that stop it.
public sealed class CheckedSlotNullCheckPlannerTests
{
    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private const CliValueKind Integer = CliValueKind.I4;
    private const CliValueKind Address = CliValueKind.ManagedAddress;

    private static readonly AssemblyIdentity Assembly = new("CheckedSlotUnitTests");
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Assembly, "Test", "Box", isValueType: false);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    private static readonly CliTypeIdentity Callback = CliTypeIdentity.Named(Assembly, "Test", "Callback", isValueType: false);
    private static readonly MethodInstanceModel Constructor = ConstructedReceiverPlannerTests.Method(0x06000002, ".ctor", Box, CliValueKind.Void);
    private static readonly MethodInstanceModel PairConstructor =
        ConstructedReceiverPlannerTests.Method(0x06000003, ".ctor", Pair, CliValueKind.Void);
    private static readonly MethodInstanceModel Get = ConstructedReceiverPlannerTests.Method(0x06000004, "Get", Box, Integer);
    private static readonly MethodInstanceModel Set = ConstructedReceiverPlannerTests.Method(0x06000005, "Set", Box, CliValueKind.Void, Integer);
    private static readonly MethodInstanceModel Owner = ConstructedReceiverPlannerTests.Method(0x06000006, "Run", Box, CliValueKind.Void);
    private static readonly MethodInstanceModel Static = StaticMethod();
    private static readonly MethodInstanceModel ArrayData = StaticMethod(0x06000008, "GetArrayDataReference");
    private static readonly MethodInstanceModel GetValue = StaticMethod(0x06000009, "InternalGetValue", [Reference, Integer]);
    private static readonly MethodInstanceModel Clone = StaticMethod(0x0600000A, "InternalClone");
    private static readonly MethodInstanceModel ElementType = StaticMethod(0x0600000B, "InternalPrimitiveElementType");
    private static readonly CilOperand Field = new CilOperand.Entity(new EntityKey(Assembly, 0x04000001));
    private static readonly CilOperand None = new CilOperand.None();
    private static readonly EntityKey CatchType = new(Assembly, 0x02000002);

    // brfalse's fall-through and brtrue's target are entered only where the slot is not null; the other side is not.
    [Theory]
    [InlineData(CilOperation.BranchIfFalse, 3, true)]
    [InlineData(CilOperation.BranchIfTrue, 3, false)]
    public void ABranchOnTheSlotProvesItOnItsNonNullSide(CilOperation test, int access, bool proven)
    {
        // ldarg.1; br(false|true) 6; ldarg.1; ldfld; pop; ret; ret
        var plan = Plan([Arg(1), (test, Target(6)), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret(), Ret()]);

        Assert.Equal(proven, plan.Contains(access));
    }

    // `do { ... } while (slot != null);` from the method's start: the caller enters the target too.
    [Fact]
    public void ATestThatLeadsBackToTheMethodsEntryProvesNothingThere()
    {
        // ldarg.1; ldfld; pop; ldarg.2; brfalse 6; nop; ldarg.1; brtrue 0; ret
        Assert.Empty(Plan([Arg(1), (CilOperation.LoadField, Field), Pop(), Arg(2), (CilOperation.BranchIfFalse, Target(6)), (CilOperation.Nop, None),
            Arg(1), (CilOperation.BranchIfTrue, Target(0)), Ret()]));
    }

    [Fact]
    public void BrtrueProvesItsTarget()
    {
        // ldarg.1; brtrue 3; ret; ldarg.1; ldfld; pop; ret
        Assert.Equal([4], Plan([Arg(1), (CilOperation.BranchIfTrue, Target(3)), Ret(), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]));
    }

    // dup; stloc tests the value it stores, as `is T t` and `?.` leave it.
    [Fact]
    public void ATestOfTheValueJustStoredProvesTheLocal()
    {
        // ldarg.1; dup; stloc.0; brfalse 7; ldloc.0; ldfld; pop; ret
        Assert.Equal([5], Plan([Arg(1), (CilOperation.Duplicate, None), (CilOperation.StoreLocal, Index(0)),
            (CilOperation.BranchIfFalse, Target(7)), Local(0), (CilOperation.LoadField, Field), Pop(), Ret()]));
    }

    // A comparison with ldnull either way round: bne.un enters its target, beq falls through, where the slot is not null.
    [Theory]
    [InlineData(CilOperation.BranchIfNotEqual, false)]
    [InlineData(CilOperation.BranchIfNotEqual, true)]
    [InlineData(CilOperation.BranchIfEqual, false)]
    [InlineData(CilOperation.BranchIfEqual, true)]
    public void AComparisonWithNullProvesTheSlot(CilOperation test, bool nullFirst)
    {
        (CilOperation, CilOperand)[] operands = nullFirst ? [(CilOperation.LoadNull, None), Arg(1)] : [Arg(1), (CilOperation.LoadNull, None)];
        // (operands); bne.un 4; ret; ldarg.1; ldfld; pop; ret
        // (operands); beq 6; ldarg.1; ldfld; pop; ret
        (CilOperation, CilOperand)[] code = test == CilOperation.BranchIfNotEqual
            ? [.. operands, (test, Target(4)), Ret(), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]
            : [.. operands, (test, Target(6)), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()];

        Assert.Equal([test == CilOperation.BranchIfNotEqual ? 5 : 4], Plan(code));
    }

    // Two references, or null and something that is no slot, are no test of one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AComparisonOfNoSlotWithNullProvesNothing(bool twoSlots)
    {
        // ldarg.1; ldarg.2 (or newobj; ldnull); beq 5; ldarg.1; ldfld; ret
        (CilOperation, CilOperand)[] operands = twoSlots
            ? [Arg(1), Arg(2)]
            : [(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.LoadNull, None)];
        Assert.Empty(Plan([.. operands, (CilOperation.BranchIfEqual, Target(6)), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]));
    }

    // The fact reaches the blocks the tested block dominates, past a branch that does not test the slot.
    [Fact]
    public void ATestReachesTheBlocksItsBlockDominates()
    {
        // ldarg.1; brfalse 9; ldc.i4 1; brtrue 7; ldarg.1; ldfld; pop; ldarg.1; ldfld; pop; ret
        var plan = Plan([Arg(1), (CilOperation.BranchIfFalse, Target(10)), Int(1), (CilOperation.BranchIfTrue, Target(7)),
            Arg(1), (CilOperation.LoadField, Field), Pop(), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]);

        Assert.Equal([5, 8], plan.Order());
    }

    // A store anywhere among the blocks the tested block dominates stops the fact there, wherever the dominator tree's
    // walk puts it; the tested block's own access, before any store, holds. A store on the null side does not matter.
    [Theory]
    [InlineData("outside", new[] { 6, 11, 17 })]
    [InlineData("middle", new[] { 6 })]
    [InlineData("join", new[] { 6 })]
    public void AStoreUnderTheTestedBlockStopsTheFactThere(string store, int[] proven)
    {
        (CilOperation, CilOperand) At(string place) => store == place ? (CilOperation.StoreArgument, Index(1)) : Pop();
        // ldarg.1; brtrue 5 | ldnull; (store); ret
        // ldarg.1; ldfld; pop; ldc.i4 1; brtrue 16 | ldarg.1; ldfld; pop; ldnull; (store); br 20
        // ldarg.1; ldfld; pop; nop | ldnull; (store); ret
        var plan = Plan([Arg(1), (CilOperation.BranchIfTrue, Target(5)), (CilOperation.LoadNull, None), At("outside"), Ret(),
            Arg(1), (CilOperation.LoadField, Field), Pop(), Int(1), (CilOperation.BranchIfTrue, Target(16)),
            Arg(1), (CilOperation.LoadField, Field), Pop(), (CilOperation.LoadNull, None), At("middle"), (CilOperation.Branch, Target(20)),
            Arg(1), (CilOperation.LoadField, Field), Pop(), Nop(),
            (CilOperation.LoadNull, None), At("join"), Ret()]);

        Assert.Equal(proven, plan.Order());
    }

    // Within a block a store ends the fact unless it stores a value known non-null; a value loaded before the store keeps
    // what it was.
    [Fact]
    public void AStoreInTheTestedBlockEndsTheFactThere()
    {
        // ldarg.1; brfalse 11; ldarg.1; ldnull; starg.1; ldfld; pop; ldarg.1; ldfld; pop; ret; ret
        var plan = Plan([Arg(1), (CilOperation.BranchIfFalse, Target(11)), Arg(1), (CilOperation.LoadNull, None),
            (CilOperation.StoreArgument, Index(1)), (CilOperation.LoadField, Field), Pop(), Arg(1), (CilOperation.LoadField, Field),
            Pop(), Ret(), Ret()]);

        Assert.Equal([5], plan);
    }

    // An access of a value proves every slot the block stored that value to, as an inlined constructor's reads of its
    // argument prove the field it stored it to, but not one stored again since, nor one whose address is taken.
    [Theory]
    [InlineData("copy", new[] { 6, 9 })]
    [InlineData("stored again", new[] { 11 })]
    [InlineData("exposed", new[] { 11 })]
    public void AnAccessProvesTheCopiesOfItsSlot(string shape, int[] proven)
    {
        // ldarg.1; stloc.0; (ldnull; stloc.0 | ldloca.0; pop); ldarg.1; ldfld; pop; ldloc.0; ldfld; pop; ldarg.1; ldfld; pop; ret
        (CilOperation, CilOperand)[] between = shape switch
        {
            "stored again" => [(CilOperation.LoadNull, None), (CilOperation.StoreLocal, Index(0))],
            "exposed" => [(CilOperation.LoadLocalAddress, Index(0)), Pop()],
            _ => [],
        };

        var plan = Plan([Arg(1), (CilOperation.StoreLocal, Index(0)), .. between, Arg(1), (CilOperation.LoadField, Field), Pop(),
            Local(0), (CilOperation.LoadField, Field), Pop(), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]);

        Assert.Equal(proven, plan.Order());
    }

    // The copy's value may still be on the stack when an access of the slot it came from proves it.
    [Fact]
    public void AnAccessProvesACopysValueLoadedBeforeIt()
    {
        // ldarg.1; stloc.0; ldloc.0; ldarg.1; ldfld; pop; ldfld; pop; ret
        Assert.Equal([6], Plan([Arg(1), (CilOperation.StoreLocal, Index(0)), Local(0), Arg(1), (CilOperation.LoadField, Field), Pop(),
            (CilOperation.LoadField, Field), Pop(), Ret()]));
    }

    // An access of a value loaded before a store of its slot proves nothing of the slot's new value.
    [Fact]
    public void AnAccessOfAValueLoadedBeforeAStoreProvesNothing()
    {
        // ldarg.1; ldnull; starg.1; ldfld; pop; ldarg.1; ldfld; pop; ret
        Assert.Empty(Plan([Arg(1), (CilOperation.LoadNull, None), (CilOperation.StoreArgument, Index(1)), (CilOperation.LoadField, Field),
            Pop(), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]));
    }

    // newobj of a class, newarr and ldstr make values that are never null, which a store passes on to the slot; a value
    // type's newobj makes no reference.
    [Theory]
    [InlineData(CilOperation.NewObject, true)]
    [InlineData(CilOperation.NewArray, true)]
    [InlineData(CilOperation.LoadString, true)]
    [InlineData(CilOperation.LoadNull, false)]
    public void AStoredNewValueIsKnownNonNull(CilOperation make, bool proven)
    {
        (CilOperation, CilOperand)[] made = make switch
        {
            CilOperation.NewObject => [(make, new CilOperand.MethodInstance(Constructor))],
            CilOperation.NewArray => [Int(1), (make, None)],
            CilOperation.LoadString => [(make, new CilOperand.UserString("a"))],
            _ => [(make, None)],
        };
        // (make); stloc.0; ldloc.0; ldlen; pop; ret
        (CilOperation, CilOperand)[] code = [.. made, (CilOperation.StoreLocal, Index(0)), Local(0), (CilOperation.LoadArrayLength, None), Pop(), Ret()];

        Assert.Equal(proven, Plan(code).Contains(made.Length + 2));
    }

    // An array literal fills its new array before the store: newarr; dup; the data's handle (a nop once rewritten);
    // the fill takes the copy, and the array goes on to the slot.
    [Fact]
    public void AnArrayFilledFromDataIsKnownNonNullOnceStored()
    {
        // ldc.i4.8; newarr; dup; nop; (fill); stloc.0; ldloc.0; ldlen; pop; ret
        Assert.Contains(7, Plan([Int(8), (CilOperation.NewArray, None), (CilOperation.Duplicate, None), Nop(),
            (CilOperation.InitializeArrayData, None), (CilOperation.StoreLocal, Index(0)), Local(0),
            (CilOperation.LoadArrayLength, None), Pop(), Ret()]));
    }

    // A load of a field the program never leaves null gives a reference; one of any other field may give null.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AValueLoadedFromANeverNullFieldIsKnownNonNullOnceStored(bool neverNull)
    {
        var field = CilOperands.FieldKey(Field);
        // ldarg.1; ldfld; stloc.0; ldloc.0; ldfld; pop; ret
        var plan = Plan([Arg(1), (CilOperation.LoadField, Field), (CilOperation.StoreLocal, Index(0)), Local(0),
            (CilOperation.LoadField, Field), Pop(), Ret()], nonNullFields: [neverNull ? field : field with { MetadataToken = field.MetadataToken + 1 }]);

        Assert.Equal(neverNull, plan.Contains(4));
    }

    [Fact]
    public void AValueTypeConstructionMakesNoReference()
    {
        // newobj Pair; pop; ldarg.1; ldfld; pop; ret
        Assert.Empty(Plan([(CilOperation.NewObject, new CilOperand.MethodInstance(PairConstructor)), Pop(), Arg(1),
            (CilOperation.LoadField, Field), Pop(), Ret()]));
    }

    // An access that throws on null proves the slot from there on, in the block and the blocks it dominates, and the
    // copies of its value already on the stack.
    [Fact]
    public void AnAccessProvesTheSlotFromThereOn()
    {
        // ldarg.2; ldarg.1; ldarg.1; ldfld; pop; ldfld; pop; pop; ldc.i4 1; brtrue 13; ldarg.1; ldfld; pop; ldarg.2; ldfld; pop; ret
        var plan = Plan([Arg(2), Arg(1), Arg(1), (CilOperation.LoadField, Field), Pop(), (CilOperation.LoadField, Field), Pop(), Pop(),
            Int(1), (CilOperation.BranchIfTrue, Target(13)), Arg(1), (CilOperation.LoadField, Field), Pop(), Arg(2),
            (CilOperation.LoadField, Field), Pop(), Ret()]);

        Assert.Equal([5, 11], plan.Order());
    }

    // Each access a null check guards, with its object beneath the rest of its operands; each proves the slot too.
    [Theory]
    [InlineData(CilOperation.LoadFieldAddress)]
    [InlineData(CilOperation.StoreField)]
    [InlineData(CilOperation.LoadArrayElement)]
    [InlineData(CilOperation.LoadArrayElementReference)]
    [InlineData(CilOperation.LoadArrayElementAddress)]
    [InlineData(CilOperation.StoreArrayElement)]
    [InlineData(CilOperation.StoreArrayElementReference)]
    [InlineData(CilOperation.LoadRectangularArrayElement)]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress)]
    [InlineData(CilOperation.StoreRectangularArrayElement)]
    [InlineData(CilOperation.CallVirtual)]
    public void EveryCheckedAccessIsProvenAndProves(CilOperation access)
    {
        var (operands, operand) = Operands(access);
        // ldarg.1; brfalse; ldarg.1 (operands); access; pop?; ldarg.1; operands; access; ...
        (CilOperation, CilOperand)[] use = [Arg(1), .. operands, (access, operand), .. Leftover(access)];
        var plan = Plan([.. use, .. use, Ret()]);

        Assert.Equal([use.Length + operands.Length + 1], plan);
    }

    // A direct call checks nothing: proven where the object is known, it proves nothing after.
    [Fact]
    public void ADirectCallIsProvenButProvesNothing()
    {
        // ldarg.1; call Get; pop; ldarg.1; ldfld; pop; ldarg.1; call Get; pop; ret
        var plan = Plan([Arg(1), Call(Get), Pop(), Arg(1), (CilOperation.LoadField, Field), Pop(), Arg(1), Call(Get), Pop(), Ret()]);

        Assert.Equal([7], plan);
    }

    // A static call takes no object, and an object of another kind (a value type's address) is not followed.
    [Fact]
    public void StaticCallsAndAddressesAreNoAccesses()
    {
        // ldarg.1; ldfld; pop; ldarg.1; call Static; ldloca.1; call Get; pop; ldarg.1; ldfld; pop; ret
        var plan = Plan([Arg(1), (CilOperation.LoadField, Field), Pop(), Arg(1), Call(Static), (CilOperation.LoadLocalAddress, Index(1)),
            Call(Get), Pop(), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]);

        Assert.Equal([9], plan);
    }

    // GetArrayDataReference checks its array, a static call's only argument: proven where a test or an earlier access
    // found the array non-null, as a vectorized loop's entry check does, and proving it from the call on.
    [Fact]
    public void GetArrayDataReferenceIsAnAccessOfItsArray()
    {
        // ldarg.1; call ArrayData; pop; ldarg.1; call ArrayData; pop; ldarg.1; ldfld; pop; ret
        var plan = Plan([Arg(1), Call(ArrayData), Pop(), Arg(1), Call(ArrayData), Pop(), Arg(1), (CilOperation.LoadField, Field), Pop(),
            Ret()]);

        Assert.Equal([4, 7], plan);
    }

    [Fact]
    public void ANullTestProvesGetArrayDataReferencesArray()
    {
        // ldarg.1; brfalse 5; ldarg.1; call ArrayData; pop; ret
        Assert.Equal([3], Plan([Arg(1), (CilOperation.BranchIfFalse, Target(5)), Arg(1), Call(ArrayData), Pop(), Ret()]));
    }

    // Array's InternalGetValue checks the array it takes first, beneath its index.
    [Fact]
    public void AStaticIntrinsicChecksTheArrayItTakesFirst()
    {
        // ldarg.1; ldc.i4.0; call GetValue; pop; ldarg.1; ldc.i4.0; call GetValue; pop; ret
        Assert.Equal([6], Plan([Arg(1), Int(0), Call(GetValue), Pop(), Arg(1), Int(0), Call(GetValue), Pop(), Ret()]));
    }

    // Array's InternalPrimitiveElementType checks its only argument, as GetArrayDataReference does.
    [Fact]
    public void ThePrimitiveElementTypeIntrinsicChecksItsArray()
    {
        // ldarg.1; call ElementType; pop; ldarg.1; call ElementType; pop; ret
        Assert.Equal([4], Plan([Arg(1), Call(ElementType), Pop(), Arg(1), Call(ElementType), Pop(), Ret()]));
    }

    // Only those intrinsics: another static call of one reference, unknown to the registry, takes no object.
    [Fact]
    public void AStaticCallOfAnotherMethodIsNoAccess()
    {
        // ldarg.1; call Static; ldarg.1; call Static; ret
        Assert.Empty(Plan([Arg(1), Call(Static), Arg(1), Call(Static), Ret()]));
    }

    // An intrinsic whose emitter does not check its array, as Array's InternalClone, takes no object either.
    [Fact]
    public void AStaticIntrinsicThatDoesNotCheckItsArrayIsNoAccess()
    {
        // ldarg.1; call Clone; pop; ldarg.1; call Clone; pop; ret
        Assert.Empty(Plan([Arg(1), Call(Clone), Pop(), Arg(1), Call(Clone), Pop(), Ret()]));
    }

    // A one-dimensional array type on a rectangular access has no rank to read.
    [Fact]
    public void ARectangularAccessWithoutARankIsNoAccess()
    {
        var operand = new CilOperand.TypeIdentity(CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("primitive:int", CliValueKind.I4, true)));
        // ldarg.1; ldc.i4 0; ldelem(rank 1); pop; ldarg.1; ldlen; pop; ret
        Assert.Empty(Plan([Arg(1), Int(0), (CilOperation.LoadRectangularArrayElement, operand), Pop(), Arg(1),
            (CilOperation.LoadArrayLength, None), Pop(), Ret()]));
    }

    // A join, a branch to the next instruction and a block that branches to itself enter no block on the test alone.
    [Theory]
    [InlineData("join")]
    [InlineData("next")]
    [InlineData("self")]
    public void ABlockOtherEdgesEnterIsNotProven(string shape)
    {
        (CilOperation, CilOperand)[] code = shape switch
        {
            // ldarg.1; brfalse 4; ldc.i4 1; pop; ldarg.1; ldfld; pop; ret
            "join" => [Arg(1), (CilOperation.BranchIfFalse, Target(4)), Int(1), Pop(), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()],
            // ldarg.1; brtrue 2; ldarg.1; ldfld; pop; ret
            "next" => [Arg(1), (CilOperation.BranchIfTrue, Target(2)), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()],
            // ldarg.1; brtrue 0; ldarg.1; ldfld; pop; ret
            _ => [Arg(1), (CilOperation.BranchIfTrue, Target(0)), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()],
        };

        Assert.Empty(Plan(code));
    }

    // A slot whose address the method takes can change without a store, so no test, access or store proves it.
    [Fact]
    public void AnExposedSlotIsNotFollowed()
    {
        // ldarga.1; pop; newobj; starg.1; ldarg.1; brfalse 11; ldarg.1; ldfld; pop; ldarg.1; ldfld; pop; ret
        Assert.Empty(Plan([(CilOperation.LoadArgumentAddress, Index(1)), Pop(), (CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)),
            (CilOperation.StoreArgument, Index(1)), Arg(1), (CilOperation.BranchIfFalse, Target(12)), Arg(1),
            (CilOperation.LoadField, Field), Pop(), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]));
    }

    // A leave goes to its target past the finally it runs, which can store the slot unseen, so a slot a finally stores
    // keeps no fact past its block; one a catch that rethrows stores does, the catch rooting its own blocks.
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally, false)]
    [InlineData(CilExceptionRegionKind.Catch, true)]
    public void AFinallyThatStoresTheSlotStopsTheFact(CilExceptionRegionKind kind, bool proven)
    {
        // try { ldarg.1; ldfld; pop; leave 8 } handler { nop / pop; ldnull; starg.1; endfinally / rethrow }
        // ldarg.1; ldfld; pop; ret
        (CilOperation, CilOperand)[] handler = kind == CilExceptionRegionKind.Finally
            ? [Nop(), (CilOperation.LoadNull, None), (CilOperation.StoreArgument, Index(1)), (CilOperation.EndFinally, None)]
            : [Pop(), (CilOperation.LoadNull, None), (CilOperation.StoreArgument, Index(1)), (CilOperation.Rethrow, None)];
        var plan = Plan([Arg(1), (CilOperation.LoadField, Field), Pop(), (CilOperation.Leave, Target(8)), .. handler,
            Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()],
            starts: kind == CilExceptionRegionKind.Catch ? new() { [4] = [Reference] } : null,
            regions: [new CilExceptionRegion(kind, 0, 4, 4, 4, kind == CilExceptionRegionKind.Catch ? CatchType : null, null)]);

        Assert.Equal(proven, plan.Contains(9));
    }

    // A handler is entered from wherever its protected block throws, so nothing the protected block proved reaches it.
    [Fact]
    public void NoFactReachesAHandler()
    {
        // try { ldarg.1; ldfld; pop; leave 9 } catch { pop; ldarg.1; ldfld; pop; leave 9 } ret
        var plan = Plan([Arg(1), (CilOperation.LoadField, Field), Pop(), (CilOperation.Leave, Target(9)), Pop(), Arg(1),
            (CilOperation.LoadField, Field), Pop(), (CilOperation.Leave, Target(9)), Ret()],
            starts: new() { [4] = [Reference] },
            regions: [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 4, 4, 5, CatchType, null)]);

        Assert.Empty(plan);
    }

    // A known-argument copy's argument fixed to an object is that object at every call, so its accesses are proven from
    // entry, unless the method stores the argument or takes its address; a fixed null proves nothing.
    [Theory]
    [InlineData("delegate", true)]
    [InlineData("exact", true)]
    [InlineData("null", false)]
    [InlineData("stored", false)]
    [InlineData("exposed", false)]
    public void AnArgumentFixedToAnObjectIsProvenFromEntry(string fixedTo, bool proven)
    {
        KnownValue value = fixedTo switch
        {
            "delegate" => new KnownDelegateObject(Callback, Static),
            "null" => KnownNull.Instance,
            _ => new KnownExactObject(Box),
        };
        // [ldnull; starg.1 | ldarga.1; pop]; ldarg.1; ldfld; pop; ret
        (CilOperation, CilOperand)[] prologue = fixedTo switch
        {
            "stored" => [(CilOperation.LoadNull, None), (CilOperation.StoreArgument, Index(1))],
            "exposed" => [(CilOperation.LoadArgumentAddress, Index(1)), Pop()],
            _ => [],
        };

        var plan = Plan([.. prologue, Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()],
            known: KnownArgumentSet.Of([new(1, value)]));

        Assert.Equal(proven, plan.Contains(prologue.Length + 1));
    }

    // An argument no caller passes null, whose test the program's reducer decided, is non-null from the start: everywhere
    // when the method never stores it, otherwise until the first store, and only where nothing branches back to the start
    // (a store before such a branch reaches the start again). One whose address the method takes may change unseen.
    [Theory]
    [InlineData("never stored", new[] { 1 })]
    [InlineData("not recorded", new int[0])]
    [InlineData("exposed", new int[0])]
    [InlineData("stored after", new[] { 1 })]
    [InlineData("stored first", new int[0])]
    [InlineData("start entered again", new int[0])]
    public void AnArgumentNoCallerPassesNullIsProvenFromTheStartToItsFirstStore(string shape, int[] expected)
    {
        (CilOperation, CilOperand)[] access = [Arg(1), (CilOperation.LoadField, Field), Pop()];
        (CilOperation, CilOperand)[] store = [(CilOperation.LoadNull, None), (CilOperation.StoreArgument, Index(1))];
        (CilOperation, CilOperand)[] code = shape switch
        {
            // ldarga.1; pop; ldarg.1; ldfld; pop; ret
            "exposed" => [(CilOperation.LoadArgumentAddress, Index(1)), Pop(), .. access, Ret()],
            // ldarg.1; ldfld; pop; ldnull; starg.1; ldc.i4.1; brtrue 7; ldarg.1; ldfld; pop; ret
            "stored after" => [.. access, .. store, Int(1), (CilOperation.BranchIfTrue, Target(7)), .. access, Ret()],
            // ldnull; starg.1; ldarg.1; ldfld; pop; ret
            "stored first" => [.. store, .. access, Ret()],
            // ldarg.1; ldfld; pop; ldnull; starg.1; ldc.i4.1; brtrue 0; ret
            "start entered again" => [.. access, .. store, Int(1), (CilOperation.BranchIfTrue, Target(0)), Ret()],
            _ => [.. access, Ret()],
        };
        var offset = shape == "exposed" ? 3 : shape == "stored first" ? 3 : 1;

        var plan = Plan(code, nonNull: shape == "not recorded" ? [] : [1]);

        Assert.Equal(expected.Length != 0, plan.Contains(offset));
        if (shape == "stored after") Assert.DoesNotContain(8, plan);
    }

    // Like a fixed object argument, an argument no caller passes null that the method never stores reaches its handlers;
    // one it stores keeps its fact out of them. An argument both fixed to an object and recorded is counted once.
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public void AnArgumentNoCallerPassesNullThatIsNeverStoredIsProvenInAHandler(bool stored, bool alsoFixed, bool proven)
    {
        // try { [ldnull; starg.1]; ldarg.1; ldfld; pop; leave } catch { pop; ldarg.1; ldfld; pop; leave } ret
        (CilOperation, CilOperand)[] prologue = stored ? [(CilOperation.LoadNull, None), (CilOperation.StoreArgument, Index(1))] : [];
        var start = prologue.Length;
        var end = start + 9;
        var plan = Plan([.. prologue, Arg(1), (CilOperation.LoadField, Field), Pop(), (CilOperation.Leave, Target(end)), Pop(), Arg(1),
            (CilOperation.LoadField, Field), Pop(), (CilOperation.Leave, Target(end)), Ret()],
            starts: new() { [start + 4] = [Reference] },
            regions: [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, start + 4, start + 4, 5, CatchType, null)],
            known: alsoFixed ? KnownArgumentSet.Of([new(1, new KnownExactObject(Box))]) : null,
            nonNull: [1]);

        Assert.Equal(proven, plan.Contains(start + 6));
    }

    // A body with no method instance has no fixed arguments, so an argument's first access is checked.
    [Fact]
    public void ABodyWithoutAMethodInstanceFixesNoArgument()
    {
        var plan = Plan([Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()], withoutInstance: true);

        Assert.DoesNotContain(1, plan);
    }

    // A fixed object argument the method never stores reaches its handlers too, unlike a fact a test or an access
    // found (NoFactReachesAHandler).
    [Fact]
    public void AnArgumentFixedToAnObjectIsProvenInAHandler()
    {
        // try { ldarg.1; ldfld; pop; leave 9 } catch { pop; ldarg.1; ldfld; pop; leave 9 } ret
        var plan = Plan([Arg(1), (CilOperation.LoadField, Field), Pop(), (CilOperation.Leave, Target(9)), Pop(), Arg(1),
            (CilOperation.LoadField, Field), Pop(), (CilOperation.Leave, Target(9)), Ret()],
            starts: new() { [4] = [Reference] },
            regions: [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 4, 4, 5, CatchType, null)],
            known: KnownArgumentSet.Of([new(1, new KnownExactObject(Box))]));

        Assert.Equal([1, 6], plan.Order());
    }

    // A value a block starts with comes from elsewhere and is not followed; neither is the stack past an instruction
    // without a recorded stack or one whose effect is unknown.
    [Fact]
    public void ValuesTheTrackerCannotFollowAreUnknown()
    {
        // ldarg.1; ldfld; pop; ldarg.1; ldc.i4 1; brtrue 6; ldfld; pop; ret
        var carried = Plan([Arg(1), (CilOperation.LoadField, Field), Pop(), Arg(1), Int(1), (CilOperation.BranchIfTrue, Target(6)),
            (CilOperation.LoadField, Field), Pop(), Ret()]);
        Assert.DoesNotContain(6, carried);

        // ldarg.1; ldfld; pop; ldarg.1; (no stack) nop; ldfld; pop; ldarg.1; call ?; ldfld; pop; ret
        var unknown = Plan([Arg(1), (CilOperation.LoadField, Field), Pop(), Arg(1), Nop(), (CilOperation.LoadField, Field), Pop(),
            Arg(1), (CilOperation.Call, None), (CilOperation.LoadField, Field), Pop(), Ret()], omitted: 4);
        Assert.Empty(unknown);
    }

    // A branch without a recorded stack tests nothing.
    [Fact]
    public void ABranchWithoutAStackProvesNothing()
    {
        // ldarg.1; brfalse 5; ldarg.1; ldfld; pop; ret, with the branch's stack missing
        Assert.Empty(Plan([Arg(1), (CilOperation.BranchIfFalse, Target(5)), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()],
            omitted: 1));
    }

    // A branch on an integer, or on a reference no slot holds, tests no slot.
    [Fact]
    public void ABranchOnNoSlotProvesNothing()
    {
        // ldc.i4 1; brfalse 5; ldarg.1; ldfld; pop; ret | ldarg.1; call Get; brfalse...
        Assert.Empty(Plan([Int(1), (CilOperation.BranchIfFalse, Target(5)), Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]));
        Assert.Empty(Plan([(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor)), (CilOperation.BranchIfFalse, Target(5)),
            Arg(1), (CilOperation.LoadField, Field), Pop(), Ret()]));
    }

    // A store in a block no path reaches never runs.
    [Fact]
    public void AnUnreachableStoreDoesNotMatter()
    {
        // ldarg.1; brfalse 11; ldc.i4 1; brtrue 11; ldarg.1; ldfld; pop; ret | ldnull; starg.1; ret | ret
        var plan = Plan([Arg(1), (CilOperation.BranchIfFalse, Target(11)), Int(1), (CilOperation.BranchIfTrue, Target(11)), Arg(1),
            (CilOperation.LoadField, Field), Pop(), Ret(), (CilOperation.LoadNull, None), (CilOperation.StoreArgument, Index(1)), Ret(),
            Ret()]);

        Assert.Equal([5], plan);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var calls = new Calls();
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var intrinsics = new Intrinsics();
        Assert.Throws<ArgumentNullException>(() => new CheckedSlotNullCheckPlanner(null!, new StackEffectResolver(calls), calls, new ObjectReferenceAccesses(calls, intrinsics), new AddressTakenVariableFinder(), new SlotCopyRecorder(), new FinallyStoredVariableFinder(new SlotAccessReader())));
        Assert.Throws<ArgumentNullException>(() => new CheckedSlotNullCheckPlanner(dominance, null!, calls, new ObjectReferenceAccesses(calls, intrinsics), new AddressTakenVariableFinder(), new SlotCopyRecorder(), new FinallyStoredVariableFinder(new SlotAccessReader())));
        Assert.Throws<ArgumentNullException>(() => new CheckedSlotNullCheckPlanner(dominance, new StackEffectResolver(calls), null!, new ObjectReferenceAccesses(calls, intrinsics), new AddressTakenVariableFinder(), new SlotCopyRecorder(), new FinallyStoredVariableFinder(new SlotAccessReader())));
        Assert.Throws<ArgumentNullException>(() => new CheckedSlotNullCheckPlanner(dominance, new StackEffectResolver(calls), calls, null!, new AddressTakenVariableFinder(), new SlotCopyRecorder(), new FinallyStoredVariableFinder(new SlotAccessReader())));
        Assert.Throws<ArgumentNullException>(() => new CheckedSlotNullCheckPlanner(dominance, new StackEffectResolver(calls), calls, new ObjectReferenceAccesses(calls, intrinsics), null!, new SlotCopyRecorder(), new FinallyStoredVariableFinder(new SlotAccessReader())));
        Assert.Throws<ArgumentNullException>(() => new CheckedSlotNullCheckPlanner(dominance, new StackEffectResolver(calls), calls, new ObjectReferenceAccesses(calls, intrinsics), new AddressTakenVariableFinder(), null!, new FinallyStoredVariableFinder(new SlotAccessReader())));
        Assert.Throws<ArgumentNullException>(() => new CheckedSlotNullCheckPlanner(dominance, new StackEffectResolver(calls), calls, new ObjectReferenceAccesses(calls, intrinsics), new AddressTakenVariableFinder(), new SlotCopyRecorder(), null!));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!));
    }

    // The access's operands beneath and above its object, and its operand.
    private static ((CilOperation, CilOperand)[] Operands, CilOperand Operand) Operands(CilOperation access)
    {
        var rectangular = new CilOperand.TypeIdentity(CliTypeIdentity.Array(CliTypeIdentity.Primitive("primitive:int", CliValueKind.I4, true), 2));
        return access switch
        {
            CilOperation.LoadFieldAddress => ([], Field),
            CilOperation.StoreField => ([Int(1)], Field),
            CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or CilOperation.LoadArrayElementAddress => ([Int(0)], None),
            CilOperation.StoreArrayElement => ([Int(0), Int(1)], None),
            CilOperation.StoreArrayElementReference => ([Int(0), (CilOperation.LoadNull, None)], None),
            CilOperation.LoadRectangularArrayElement or CilOperation.LoadRectangularArrayElementAddress => ([Int(0), Int(0)], rectangular),
            CilOperation.StoreRectangularArrayElement => ([Int(0), Int(0), Int(1)], rectangular),
            _ => ([Int(1)], new CilOperand.MethodInstance(Set)),
        };
    }

    // What an access leaves on the stack, popped.
    private static (CilOperation, CilOperand)[] Leftover(CilOperation access) => access is CilOperation.StoreField or
        CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference or CilOperation.StoreRectangularArrayElement or
        CilOperation.CallVirtual
        ? []
        : [Pop()];

    private static (CilOperation, CilOperand) Arg(int index) => (CilOperation.LoadArgument, Index(index));

    private static (CilOperation, CilOperand) Local(int index) => (CilOperation.LoadLocal, Index(index));

    private static (CilOperation, CilOperand) Int(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static (CilOperation, CilOperand) Call(MethodInstanceModel method) => (CilOperation.Call, new CilOperand.MethodInstance(method));

    private static (CilOperation, CilOperand) Pop() => (CilOperation.Pop, None);

    private static (CilOperation, CilOperand) Nop() => (CilOperation.Nop, None);

    private static (CilOperation, CilOperand) Ret() => (CilOperation.Return, None);

    private static CilOperand.Index Index(int index) => new(index);

    private static CilOperand.BranchTarget Target(int offset) => new(offset);

    private static MethodInstanceModel StaticMethod(int token = 0x06000007, string name = "Use", CliValueKind[]? parameters = null)
    {
        var signature = MethodSignatureModel.Create(name == "Use" ? CliValueKind.Void : Address, parameters ?? [Reference]);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name,
            true, signature, 1), Box, [], signature);
    }

    private static ImmutableHashSet<int> Plan(
        (CilOperation Operation, CilOperand Operand)[] code,
        Dictionary<int, CliValueKind[]>? starts = null,
        int? omitted = null,
        ImmutableArray<CilExceptionRegion> regions = default,
        KnownArgumentSet? known = null,
        bool withoutInstance = false,
        ImmutableHashSet<int>? nonNull = null,
        ImmutableHashSet<EntityKey>? nonNullFields = null)
    {
        var body = new CilMethodBody(Owner.Definition, 8, [Reference, Reference],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            MethodInstance = withoutInstance ? null : known is null ? Owner : Owner with { KnownArguments = known },
            ExceptionRegions = regions.IsDefault ? [] : regions,
            NonNullArguments = nonNull ?? [],
            NonNullFields = nonNullFields ?? [],
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var stacks = Stacks(code, starts ?? []);
        var flow = new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            stacks.Select((stack, offset) => (stack, offset)).Where(entry => entry.offset != omitted)
                .ToImmutableDictionary(entry => entry.offset, entry => entry.stack));
        return Planner().Plan(flow);
    }

    // Each instruction's entry stack, followed in order: a branch records its target's, an instruction that ends a run
    // starts the next from its recorded one or empty, and `starts` sets a handler's.
    private static ImmutableArray<CliValueKind>[] Stacks(
        (CilOperation Operation, CilOperand Operand)[] code,
        Dictionary<int, CliValueKind[]> starts)
    {
        var stacks = new ImmutableArray<CliValueKind>[code.Length];
        var recorded = new Dictionary<int, List<CliValueKind>>();
        var stack = new List<CliValueKind>();
        var ended = false;
        for (var offset = 0; offset < code.Length; offset++)
        {
            if (starts.TryGetValue(offset, out var start)) stack = [.. start];
            else if (ended) stack = recorded.TryGetValue(offset, out var target) ? [.. target] : [];
            ended = false;
            stacks[offset] = [.. stack];
            var (operation, operand) = code[offset];
            switch (operation)
            {
                case CilOperation.LoadArgument or CilOperation.LoadLocal or CilOperation.LoadNull or CilOperation.LoadString:
                    stack.Add(Reference);
                    break;
                case CilOperation.LoadInt32:
                    stack.Add(Integer);
                    break;
                case CilOperation.LoadArgumentAddress or CilOperation.LoadLocalAddress:
                    stack.Add(Address);
                    break;
                case CilOperation.StoreArgument or CilOperation.StoreLocal or CilOperation.Pop or CilOperation.InitializeArrayData:
                    stack.RemoveAt(stack.Count - 1);
                    break;
                case CilOperation.Duplicate:
                    stack.Add(stack[^1]);
                    break;
                case CilOperation.NewObject:
                    stack.Add(((CilOperand.MethodInstance)operand).Value.DeclaringType.IsValueType ? CliValueKind.ValueType : Reference);
                    break;
                case CilOperation.NewArray:
                    stack[^1] = Reference;
                    break;
                case CilOperation.LoadField or CilOperation.LoadArrayLength:
                    stack[^1] = Integer;
                    break;
                case CilOperation.LoadFieldAddress:
                    stack[^1] = Address;
                    break;
                case CilOperation.StoreField:
                    stack.RemoveRange(stack.Count - 2, 2);
                    break;
                case CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or CilOperation.LoadArrayElementAddress:
                    stack.RemoveAt(stack.Count - 1);
                    stack[^1] = operation == CilOperation.LoadArrayElementAddress ? Address : Integer;
                    break;
                case CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference:
                    stack.RemoveRange(stack.Count - 3, 3);
                    break;
                case CilOperation.LoadRectangularArrayElement or CilOperation.LoadRectangularArrayElementAddress:
                    var rank = ((CilOperand.TypeIdentity)operand).Value.ArrayRank;
                    stack.RemoveRange(stack.Count - rank, rank);
                    stack[^1] = operation == CilOperation.LoadRectangularArrayElementAddress ? Address : Integer;
                    break;
                case CilOperation.StoreRectangularArrayElement:
                    stack.RemoveRange(stack.Count - 4, 4);
                    break;
                case CilOperation.Call or CilOperation.CallVirtual when operand is CilOperand.MethodInstance { Value: var method }:
                    var taken = method.Signature.ParameterTypes.Length + (method.Definition.IsStatic ? 0 : 1);
                    stack.RemoveRange(stack.Count - taken, taken);
                    if (method.Signature.ReturnType != CliValueKind.Void) stack.Add(method.Signature.ReturnType);
                    break;
                case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                    stack.RemoveAt(stack.Count - 1);
                    recorded[((CilOperand.BranchTarget)operand).Offset] = [.. stack];
                    break;
                case CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual:
                    stack.RemoveRange(stack.Count - 2, 2);
                    recorded[((CilOperand.BranchTarget)operand).Offset] = [.. stack];
                    break;
                case CilOperation.Branch:
                    recorded[((CilOperand.BranchTarget)operand).Offset] = [.. stack];
                    ended = true;
                    break;
                case CilOperation.Leave:
                    recorded[((CilOperand.BranchTarget)operand).Offset] = [];
                    ended = true;
                    break;
                case CilOperation.Return or CilOperation.EndFinally or CilOperation.Rethrow:
                    ended = true;
                    break;
            }
        }
        return stacks;
    }

    private static CheckedSlotNullCheckPlanner Planner()
    {
        var calls = new Calls();
        return new(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new StackEffectResolver(calls), calls,
            new ObjectReferenceAccesses(calls, new Intrinsics()), new AddressTakenVariableFinder(), new SlotCopyRecorder(), new FinallyStoredVariableFinder(new SlotAccessReader()));
    }

    // Knows GetArrayDataReference, InternalGetValue, InternalPrimitiveElementType and InternalClone only.
    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic value)
        {
            value = method == GetValue.Definition.Key ? RuntimeIntrinsic.ArrayGetValue
                : method == ElementType.Definition.Key ? RuntimeIntrinsic.ArrayPrimitiveElementType
                : method == Clone.Definition.Key ? RuntimeIntrinsic.ArrayClone
                : RuntimeIntrinsic.GetArrayDataReference;
            return method == ArrayData.Definition.Key || method == GetValue.Definition.Key ||
                method == ElementType.Definition.Key || method == Clone.Definition.Key;
        }
    }

    // Resolves each method operand to its method instance.
    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject
                ? (instruction.Operand as CilOperand.MethodInstance)?.Value
                : null;
    }
}
