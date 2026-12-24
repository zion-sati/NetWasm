// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// `Take(keys[i], o.F)`: a call that takes a whole array element by its fields reads them in place, at the call, when
// nothing between the element's load and the call writes memory, calls or collects. A call between, a store between, a
// call that runs no body of its own (unless it is virtual, as its targets all take the element so), a constructor, a
// parameter not passed by its fields, or a selector without the classifiers keeps the element's copy; an element's
// address read between writes nothing. StructConventionDifferentialTests covers what C# programs reach. A value read from a local or
// argument that waits beneath a call's arguments, or beneath a write, is read in place by its consumer only when no
// address of its slot escapes (through which the call or an unnamed write could change it) and no write goes through
// the slot's own address; PendingValueCopyCorpusTests covers the C# shapes.
public sealed class DirectValueLoadSelectorTests
{
    private static readonly AssemblyIdentity Assembly = new("DirectValueLoadSelectorUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    private static readonly FieldInstanceModel F =
        new(new(new(Assembly, 0x04000001), new(Assembly, 0x02000003), "F", CliValueKind.I4, false), Int32, Int32);

    [Theory]
    [InlineData("in place", true)]
    [InlineData("virtual", true)]
    [InlineData("virtual no body", true)]
    [InlineData("call between", false)]
    [InlineData("store between", false)]
    [InlineData("no body", false)]
    [InlineData("not by fields", false)]
    [InlineData("no classifiers", false)]
    [InlineData("constructor", false)]
    public void ACallTakingAnElementByItsFieldsReadsItInPlace(string scenario, bool selected)
    {
        var virtualCall = scenario is "virtual" or "virtual no body";
        var constructor = scenario == "constructor";
        var take = Method(0x06000001, constructor ? ".ctor" : "Take", isStatic: !virtualCall && !constructor, isVirtual: virtualCall,
            new MethodSignatureModel(Int32, [scenario == "not by fields" ? Int32 : Pair, Int32]));
        var other = Method(0x06000002, "Other", isStatic: true, isVirtual: false, new MethodSignatureModel(Int32, []));
        ImmutableArray<CilInstruction> instructions =
        [
            .. virtualCall ? [I(0, CilOperation.LoadNull)] : Array.Empty<CilInstruction>(),
            I(1, CilOperation.LoadNull),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(3, CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Pair)),
            .. scenario switch
            {
                "call between" => (CilInstruction[])[I(4, CilOperation.Call, new CilOperand.MethodInstance(other))],
                "store between" =>
                [
                    I(4, CilOperation.LoadNull),
                    I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                    I(6, CilOperation.StoreField, new CilOperand.FieldInstance(F)),
                    I(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
                ],
                _ => [I(4, CilOperation.LoadNull), I(5, CilOperation.LoadField, new CilOperand.FieldInstance(F))],
            },
            I(8, constructor ? CilOperation.NewObject : virtualCall ? CilOperation.CallVirtual : CilOperation.Call,
                new CilOperand.MethodInstance(take)),
            I(9, CilOperation.Pop),
        ];
        var selector = scenario == "no classifiers"
            ? Selector()
            : Selector(new Shapes(), new Bodies(scenario is not ("no body" or "virtual no body")));

        var method = Method(instructions);

        var chosen = ((IDirectValueLoadSelector)selector).Select(method);

        Assert.Equal(selected, chosen.Contains(ElementLoad(method)));
    }

    // Two elements wait for one call: a call that takes neither, between them and their call, writes either.
    [Fact]
    public void ACallBetweenLeavesEveryElementBeneathItsArgumentsCopied()
    {
        var take = Method(0x06000001, "Take", isStatic: true, isVirtual: false, new MethodSignatureModel(Int32, [Pair, Int32]));
        var touch = Method(0x06000002, "Touch", isStatic: true, isVirtual: false, new MethodSignatureModel(Int32, [Int32]));
        ImmutableArray<CilInstruction> instructions =
        [
            I(1, CilOperation.LoadNull),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(3, CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Pair)),
            I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
            I(5, CilOperation.Call, new CilOperand.MethodInstance(touch)),
            I(6, CilOperation.Call, new CilOperand.MethodInstance(take)),
            I(7, CilOperation.Pop),
        ];

        var method = Method(instructions);

        var chosen = Selector(new Shapes(), new Bodies(true)).Select(method);

        Assert.DoesNotContain(ElementLoad(method), chosen);
    }

    // `(y, s) = (x, Bump(ref r))` in Debug CIL: ldloc x; ldloc r; call Bump; stloc s; stloc y.
    [Theory]
    [InlineData("local", false, true)]
    [InlineData("local", true, false)]
    [InlineData("argument", false, true)]
    [InlineData("argument", true, false)]
    [InlineData("constructor", false, true)]
    [InlineData("constructor", true, false)]
    public void AValueWaitingBeneathACallIsReadInPlaceOnlyWhenNoAddressOfItsSlotEscapes(string shape, bool addressed, bool selected)
    {
        var bump = Method(0x06000003, "Bump", isStatic: true, isVirtual: false, new MethodSignatureModel(Int32, [Int32]));
        var make = Method(0x06000004, ".ctor", isStatic: false, isVirtual: false,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Int32]));
        var argument = shape == "argument";
        CilInstruction[] address = !addressed ? []
            : [I(0, argument ? CilOperation.LoadArgumentAddress : CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
                I(0, CilOperation.StoreLocal, new CilOperand.Index(1))];
        ImmutableArray<CilInstruction> instructions =
        [
            .. address,
            I(0, argument ? CilOperation.LoadArgument : CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            shape == "constructor"
                ? I(0, CilOperation.NewObject, new CilOperand.MethodInstance(make))
                : I(0, CilOperation.Call, new CilOperand.MethodInstance(bump)),
            I(0, CilOperation.StoreLocal, new CilOperand.Index(2)),
            I(0, argument ? CilOperation.StoreArgument : CilOperation.StoreLocal, new CilOperand.Index(3)),
        ];
        var method = Method(instructions);
        var load = method.Header.Instructions.Single(static instruction =>
            instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument).Offset;

        var chosen = Selector().Select(method);

        Assert.Equal(selected, chosen.Contains(load));
    }

    // An element's address and a field read through it write nothing, so a value waiting beneath them is read in place.
    [Fact]
    public void AnElementsAddressLeavesAValueWaitingBeneathIt()
    {
        ImmutableArray<CilInstruction> instructions =
        [
            I(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(1, CilOperation.LoadNull),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(3, CilOperation.LoadArrayElementReference, new CilOperand.TypeIdentity(Pair)),
            I(4, CilOperation.LoadField, new CilOperand.FieldInstance(F)),
            I(5, CilOperation.StoreLocal, new CilOperand.Index(2)),
            I(6, CilOperation.StoreLocal, new CilOperand.Index(1)),
        ];
        var method = Method(instructions);

        var chosen = Selector().Select(method);

        Assert.Contains(method.Header.Instructions[0].Offset, chosen);
    }

    // `ldloc 0` waits beneath a write and is stored by `stloc 2`: a write through another slot's own address, or a read,
    // leaves it in place; a write through its own address, or through an address the walk cannot name once its address
    // escapes (a field's address or a clear through a byref local holding it too), copies it first.
    [Theory]
    [InlineData("field of another local", true)]
    [InlineData("field of itself", false)]
    [InlineData("another local cleared", true)]
    [InlineData("itself cleared", false)]
    [InlineData("another local stored whole", true)]
    [InlineData("itself stored whole", false)]
    [InlineData("field address of another local", true)]
    [InlineData("field address of itself", false)]
    [InlineData("another local read whole", true)]
    [InlineData("itself read through its address", true)]
    [InlineData("view of another local", true)]
    [InlineData("view of itself", false)]
    [InlineData("address kept in a byref local", false)]
    [InlineData("field address through a byref local", false)]
    [InlineData("cleared through a byref local", false)]
    [InlineData("argument field of another argument", true)]
    [InlineData("argument field of itself", false)]
    public void AValueWaitingBeneathAWriteIsReadInPlaceUnlessTheWriteMayReachIt(string shape, bool selected)
    {
        var view = Method(0x06000005, "As", isStatic: true, isVirtual: false, new MethodSignatureModel(Int32, [Int32]));
        var argument = shape.StartsWith("argument", StringComparison.Ordinal);
        var load = argument ? CilOperation.LoadArgument : CilOperation.LoadLocal;
        var address = argument ? CilOperation.LoadArgumentAddress : CilOperation.LoadLocalAddress;
        var store = argument ? CilOperation.StoreArgument : CilOperation.StoreLocal;
        CilInstruction[] prefix = shape.EndsWith("a byref local", StringComparison.Ordinal)
            ? [I(0, address, new CilOperand.Index(0)), I(0, CilOperation.StoreLocal, new CilOperand.Index(5))]
            : [];
        CilInstruction[] between = shape switch
        {
            "field of another local" or "argument field of another argument" =>
                [I(0, address, new CilOperand.Index(1)), One(), StoreF()],
            "field of itself" or "argument field of itself" => [I(0, address, new CilOperand.Index(0)), One(), StoreF()],
            "another local cleared" => [I(0, address, new CilOperand.Index(1)), Clear()],
            "itself cleared" => [I(0, address, new CilOperand.Index(0)), Clear()],
            "another local stored whole" =>
                [I(0, address, new CilOperand.Index(1)), I(0, CilOperation.LoadLocal, new CilOperand.Index(3)), StoreWhole()],
            "itself stored whole" =>
                [I(0, address, new CilOperand.Index(0)), I(0, CilOperation.LoadLocal, new CilOperand.Index(3)), StoreWhole()],
            "field address of another local" =>
                [I(0, address, new CilOperand.Index(1)), FieldAddress(), One(), StoreF()],
            "field address of itself" => [I(0, address, new CilOperand.Index(0)), FieldAddress(), One(), StoreF()],
            "another local read whole" =>
                [I(0, address, new CilOperand.Index(1)), I(0, CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)),
                    I(0, CilOperation.StoreLocal, new CilOperand.Index(3))],
            "itself read through its address" =>
                [I(0, address, new CilOperand.Index(0)), I(0, CilOperation.LoadField, new CilOperand.FieldInstance(F)),
                    I(0, CilOperation.StoreLocal, new CilOperand.Index(4))],
            "view of another local" =>
                [I(0, address, new CilOperand.Index(1)), I(0, CilOperation.Call, new CilOperand.MethodInstance(view)), One(),
                    StoreF()],
            "view of itself" =>
                [I(0, address, new CilOperand.Index(0)), I(0, CilOperation.Call, new CilOperand.MethodInstance(view)), One(),
                    StoreF()],
            "address kept in a byref local" => [I(0, CilOperation.LoadLocal, new CilOperand.Index(5)), One(), StoreF()],
            "field address through a byref local" =>
                [I(0, CilOperation.LoadLocal, new CilOperand.Index(5)), FieldAddress(), One(), StoreF()],
            "cleared through a byref local" => [I(0, CilOperation.LoadLocal, new CilOperand.Index(5)), Clear()],
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
        ImmutableArray<CilInstruction> instructions =
        [
            .. prefix,
            I(0, load, new CilOperand.Index(0)),
            .. between,
            I(0, store, new CilOperand.Index(2)),
        ];
        var method = Method(instructions);
        var waiting = method.Header.Instructions.Single(instruction => instruction.Operation == load &&
            CilOperandReader.GetIndex(instruction) == 0).Offset;

        var chosen = Selector().Select(method);

        Assert.Equal(selected, chosen.Contains(waiting));
    }

    // An element waits beneath a write and is stored by `stloc 2`: a local's own address writes only that local, but an
    // address read from a local may point into the array.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AnElementWaitingBeneathAWriteIsReadInPlaceOnlyWhenTheWriteNamesALocal(bool named, bool selected)
    {
        ImmutableArray<CilInstruction> instructions =
        [
            I(0, CilOperation.LoadNull),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(0, CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Pair)),
            I(0, named ? CilOperation.LoadLocalAddress : CilOperation.LoadLocal, new CilOperand.Index(1)),
            One(),
            StoreF(),
            I(0, CilOperation.StoreLocal, new CilOperand.Index(2)),
        ];
        var method = Method(instructions);

        var chosen = Selector(new Shapes(), new Bodies(true)).Select(method);

        Assert.Equal(selected, chosen.Contains(ElementLoad(method)));
    }

    // A local's address left on the stack at its block's end escapes (the walk does not follow it into the next block),
    // so a call copies a value of that local waiting beneath its arguments; popped in its own block, it does not.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AnAddressCrossingABlockBoundaryEscapes(bool crosses, bool selected)
    {
        var bump = Method(0x06000003, "Bump", isStatic: true, isVirtual: false, new MethodSignatureModel(Int32, [Int32]));
        ImmutableArray<CilInstruction> rest =
        [
            I(0, CilOperation.Pop),
            I(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
            One(),
            I(0, CilOperation.Call, new CilOperand.MethodInstance(bump)),
            I(0, CilOperation.StoreLocal, new CilOperand.Index(3)),
            I(0, CilOperation.StoreLocal, new CilOperand.Index(2)),
        ];
        ImmutableArray<CilInstruction> address = [I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0))];
        var method = crosses ? StackWalkMethods.Method(address, rest) : StackWalkMethods.Method([.. address, .. rest]);
        var waiting = method.Header.Instructions.Single(static instruction =>
            instruction.Operation == CilOperation.LoadLocal && CilOperandReader.GetIndex(instruction) == 0).Offset;

        var chosen = Selector().Select(method);

        Assert.Equal(selected, chosen.Contains(waiting));
    }

    private static CilInstruction One() => I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1));

    private static CilInstruction StoreF() => I(0, CilOperation.StoreField, new CilOperand.FieldInstance(F));

    private static CilInstruction FieldAddress() => I(0, CilOperation.LoadFieldAddress, new CilOperand.FieldInstance(F));

    private static CilInstruction Clear() => I(0, CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair));

    private static CilInstruction StoreWhole() => I(0, CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair));

    // A load whose consumer is the next instruction to run, a ret, stloc or starg, needs no snapshot of its own: nothing
    // between can change the source. Nops between run nothing (a pass that removes instructions leaves them, to keep
    // offsets); any other instruction between keeps the snapshot, as does a gap (an unreachable instruction, which has
    // no entry stack) before a nop: the nop is then not the next place the load's path reaches.
    [Theory]
    [InlineData("ldloc; ret", true)]
    [InlineData("ldloc; nop; nop; ret", true)]
    [InlineData("ldloc; nop; stloc", true)]
    [InlineData("ldarg; nop; starg", true)]
    [InlineData("ldloc; nop; dup; pop; ret", false)]
    [InlineData("ldloc; nop", false)]
    [InlineData("ldloc; gap; nop; ret", false)]
    public void ALoadItsNextInstructionCopiesNeedsNoSnapshot(string shape, bool selected)
    {
        ImmutableArray<CilInstruction> listed = [.. shape.Split("; ").Select(static (name, at) => name switch
        {
            "ldloc" => I(at, CilOperation.LoadLocal, new CilOperand.Index(0)),
            "ldarg" => I(at, CilOperation.LoadArgument, new CilOperand.Index(0)),
            "stloc" => I(at, CilOperation.StoreLocal, new CilOperand.Index(1)),
            "starg" => I(at, CilOperation.StoreArgument, new CilOperand.Index(1)),
            "nop" or "gap" => I(at, CilOperation.Nop),
            "dup" => I(at, CilOperation.Duplicate),
            "pop" => I(at, CilOperation.Pop),
            _ => I(at, CilOperation.Return),
        })];
        var method = Method(listed);
        var gap = Array.IndexOf(shape.Split("; "), "gap");
        if (gap >= 0) method = method with { InstructionEntryStacks = method.InstructionEntryStacks.Remove(gap) };

        var chosen = Selector().Select(method);

        Assert.Equal(selected, chosen.Contains(0));
    }

    [Fact]
    public void AMissingFinderFails()
    {
        Assert.Throws<ArgumentNullException>(() => new DirectValueLoadSelector(null!, new PendingWriteFinder()));
        Assert.Throws<ArgumentNullException>(() => new DirectValueLoadSelector(Escapes(), null!));
    }

    // The selector over the emitter's own escape and write rules; every call here names its method by instance, so no
    // method is looked up.
    private static DirectValueLoadSelector Selector(
        IStructResultClassifier? classifier = null, IStructConventionCallClassifier? calls = null) =>
        new(Escapes(), new PendingWriteFinder(), classifier, calls);

    private static FrameAddressEscapeFinder Escapes() =>
        new(new FrameAddressUseClassifier(), new InstructionStackEffectResolver(new NoMethods()));

    private sealed class NoMethods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new InvalidOperationException("No method was expected.");
    }

    private static MethodInstanceModel Method(int token, string name, bool isStatic, bool isVirtual, MethodSignatureModel signature)
    {
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), name, isStatic, signature,
            1)
        { IsVirtual = isVirtual };
        return new(definition, CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false), [], signature);
    }

    private static int ElementLoad(StructuredMethod method) =>
        method.Header.Instructions.Single(static instruction => instruction.Operation == CilOperation.LoadArrayElement).Offset;

    // One block of the instructions, one after another, whose entry stacks follow each instruction's effect.
    private static StructuredMethod Method(ImmutableArray<CilInstruction> listed) => StackWalkMethods.Method(listed);

    // Pair passes as its two int fields.
    private sealed class Shapes : IStructResultClassifier
    {
        public StructResultShape? Classify(CliTypeIdentity type) => type == Pair
            ? new(Pair, [new(0, 4, Int32, CliValueKind.I4), new(4, 4, Int32, CliValueKind.I4)], 8)
            : null;
    }

    private sealed class Bodies(bool runs) : IStructConventionCallClassifier
    {
        public bool CallsBody(MethodInstanceModel called) => runs;
    }
}
