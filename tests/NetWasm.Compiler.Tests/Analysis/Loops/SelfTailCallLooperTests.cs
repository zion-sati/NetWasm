// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A static method's tail call of itself becomes stores of the arguments it changes and a branch back to its start,
// after a nop that keeps the entry block free of predecessors; every shape a loop could change the meaning of keeps its
// call. The shapes print as their operations, with an argument's or local's index after a colon and a branch's target
// instruction after an at sign.
public sealed class SelfTailCallLooperTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Declaring = CliTypeIdentity.Named(Assembly, "Fixture", "Recursion", false);
    private static readonly MethodDefinitionModel Self = Method(0x06000001, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4);
    private static readonly MethodDefinitionModel Other = Method(0x06000002, CliValueKind.I4, CliValueKind.I4);

    [Fact]
    public void ATailCallOfItselfStoresTheArgumentsItChangesAndBranchesToTheStart()
    {
        // F(a - 1, b): b is the parameter itself, so it is popped and stays a parameter the method never stores.
        var body = Body(Self,
            Arg(0), Int(1), Op(CilOperation.Subtract), Arg(1), Call(Self), Op(CilOperation.Return));

        var result = Looper().Rewrite(body);

        Assert.Equal("Nop LoadArgument:0 LoadInt32:1 Subtract LoadArgument:1 Pop StoreArgument:0 Branch@1", Shape(result));
    }

    [Fact]
    public void SwappedArgumentsAreBothStoredFromTheStack()
    {
        // F(b, a): the values are on the stack before either store, so neither store reads the other's new value.
        var body = Body(Self, Arg(1), Arg(0), Call(Self), Op(CilOperation.Return));

        Assert.Equal("Nop LoadArgument:1 LoadArgument:0 StoreArgument:1 StoreArgument:0 Branch@1", Shape(Looper().Rewrite(body)));
    }

    [Theory]
    // b loaded, then stored: the value passed is b's old value, which the parameter no longer holds.
    [InlineData("load then store", "Nop LoadArgument:0 LoadArgument:1 LoadInt32:5 StoreArgument:1 StoreArgument:1 Pop Branch@1")]
    // b stored, then loaded: the value passed is the one the parameter holds.
    [InlineData("store then load", "Nop LoadArgument:0 LoadInt32:5 StoreArgument:1 LoadArgument:1 Pop Pop Branch@1")]
    // One load passed twice: dup's values are not a load of their own, so both are stored.
    [InlineData("duplicated", "Nop LoadArgument:0 Duplicate StoreArgument:1 StoreArgument:0 Branch@1")]
    // A call of unknown effect before the tail call: no argument is known to be its parameter.
    [InlineData("unknown effect", "Nop LoadArgument:0 Call LoadArgument:1 StoreArgument:1 StoreArgument:0 Branch@1")]
    public void OnlyAnUnchangedParameterOfTheSamePositionIsPopped(string shape, string expected)
    {
        var body = shape switch
        {
            "load then store" => Body(Self, Arg(0), Arg(1), Int(5), StoreArg(1), Call(Self), Op(CilOperation.Return)),
            "store then load" => Body(Self, Arg(0), Int(5), StoreArg(1), Arg(1), Call(Self), Op(CilOperation.Return)),
            "duplicated" => Body(Self, Arg(0), Op(CilOperation.Duplicate), Call(Self), Op(CilOperation.Return)),
            _ => Body(Self, Arg(0), Call(Other), Arg(1), Call(Self), Op(CilOperation.Return)),
        };

        Assert.Equal(expected, Shape(Looper().Rewrite(body)));
    }

    [Fact]
    public void EveryTailCallLoopsAndTheWalkStartsAtTheLastBranchTarget()
    {
        // if (a == 0) return F(b, b); return F(a - 1, b);  The first call's walk starts at the method's start and
        // replays the brtrue's pop; the second's starts at the brtrue's target.
        var body = Body(Self,
            Arg(0), Branch(CilOperation.BranchIfTrue, 6), Arg(1), Arg(1), Call(Self), Op(CilOperation.Return),
            Arg(0), Int(1), Op(CilOperation.Subtract), Arg(1), Call(Self), Op(CilOperation.Return));

        Assert.Equal(
            "Nop LoadArgument:0 BranchIfTrue@8 LoadArgument:1 LoadArgument:1 Pop StoreArgument:0 Branch@1 " +
            "LoadArgument:0 LoadInt32:1 Subtract LoadArgument:1 Pop StoreArgument:0 Branch@1",
            Shape(Looper().Rewrite(body)));
    }

    [Fact]
    public void AValueABranchBringsIsStoredAndAReturnABranchReachesStays()
    {
        // F(a != 0 ? a : a - 1, b) with the block at the join taking the first argument from the stack; then a branch
        // to the call's return, which keeps it.
        var joined = Body(Self,
            Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 5), Int(1), Op(CilOperation.Subtract),
            Arg(1), Call(Self), Op(CilOperation.Return));
        // b, then F(a - 1, b) when a is not zero; the brfalse returns b from the same return.
        var shared = Body(Self,
            Arg(1), Arg(0), Branch(CilOperation.BranchIfFalse, 9), Op(CilOperation.Pop), Arg(0), Int(1),
            Op(CilOperation.Subtract), Arg(1), Call(Self), Op(CilOperation.Return));

        Assert.Equal(
            "Nop LoadArgument:0 LoadArgument:0 BranchIfTrue@6 LoadInt32:1 Subtract LoadArgument:1 Pop StoreArgument:0 Branch@1",
            Shape(Looper().Rewrite(joined)));
        Assert.Equal(
            "Nop LoadArgument:1 LoadArgument:0 BranchIfFalse@12 Pop LoadArgument:0 LoadInt32:1 Subtract LoadArgument:1 Pop " +
            "StoreArgument:0 Branch@1 Return",
            Shape(Looper().Rewrite(shared)));
    }

    [Fact]
    public void ParametersLoadedBeforeAConditionalBranchAndPassedOnItsFallthroughArePopped()
    {
        // a, b, then a's test: on the fallthrough, the only way to the call, the values passed are still a and b.
        var body = Body(Self,
            Arg(0), Arg(1), Arg(0), Branch(CilOperation.BranchIfTrue, 6), Call(Self), Op(CilOperation.Return),
            Op(CilOperation.Pop), Op(CilOperation.Pop), Int(0), Op(CilOperation.Return));

        Assert.Equal(
            "Nop LoadArgument:0 LoadArgument:1 LoadArgument:0 BranchIfTrue@8 Pop Pop Branch@1 Pop Pop LoadInt32:0 Return",
            Shape(Looper().Rewrite(body)));
    }

    [Fact]
    public void ACallOfItselfAsItsFirstInstructionBranchesToItself()
    {
        // F() => F(): runaway recursion becomes a loop that never ends, as desktop's optimized code makes it.
        var body = Body(Method(0x06000005, CliValueKind.I4), Call(Method(0x06000005, CliValueKind.I4)), Op(CilOperation.Return));

        Assert.Equal("Nop Branch@1", Shape(Looper().Rewrite(body)));
    }

    [Fact]
    public void ALocalsAddressCarriedAcrossBranchesToItsStoreDoesNotStopTheLoop()
    {
        // local = a != 0 ? 2 : 1 through the local's address, held under the branches as an inlined value leaves it.
        var body = Body(Self, [CliValueKind.I4],
            Local(CilOperation.LoadLocalAddress, 0), Typed(CilOperation.InitializeObject), Local(CilOperation.LoadLocalAddress, 0),
            Arg(0), Branch(CilOperation.BranchIfTrue, 7), Int(1), Branch(CilOperation.Branch, 8), Int(2),
            Typed(CilOperation.StoreObject), Arg(0), Arg(1), Call(Self), Op(CilOperation.Return));

        Assert.Equal(
            "Nop LoadLocalAddress:0 InitializeObject LoadLocalAddress:0 LoadArgument:0 BranchIfTrue@8 LoadInt32:1 Branch@9 " +
            "LoadInt32:2 StoreObject LoadArgument:0 LoadArgument:1 Pop Pop Branch@1",
            Shape(Looper().Rewrite(body)));
    }

    [Fact]
    public void ALocalClearedWholeBeforeItIsReadDoesNotStopTheLoop()
    {
        Assert.Equal("Nop LoadLocalAddress:0 InitializeObject LoadArgument:0 LoadArgument:1 Pop Pop Branch@1",
            Shape(Looper().Rewrite(Cleared(Pair, Pair))));
    }

    [Fact]
    public void ALocalWrittenBeforeItIsReadDoesNotStopTheLoop()
    {
        var body = Body(Self, [CliValueKind.I4],
            Arg(0), Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0), Arg(1), Call(Self), Op(CilOperation.Return));

        Assert.Equal("Nop LoadArgument:0 StoreLocal:0 LoadLocal:0 LoadArgument:1 Pop StoreArgument:0 Branch@1",
            Shape(Looper().Rewrite(body)));
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("no method instance")]
    [InlineData("instance method")]
    [InlineData("NoInlining")]
    [InlineData("Intrinsic")]
    [InlineData("replaced by an intrinsic")]
    [InlineData("synchronized")]
    [InlineData("protected region")]
    [InlineData("no tail call")]
    [InlineData("calls another method")]
    [InlineData("other instantiation")]
    [InlineData("suspends")]
    [InlineData("argument address passed")]
    [InlineData("local address stored")]
    [InlineData("stack allocation")]
    [InlineData("pinned local")]
    [InlineData("other type cleared")]
    [InlineData("local read first")]
    [InlineData("unreachable")]
    [InlineData("converted argument")]
    public void EveryShapeALoopCouldChangeKeepsItsCall(string shape)
    {
        var tail = new[] { Arg(0), Arg(1), Call(Self), Op(CilOperation.Return) };
        var body = shape switch
        {
            "no method instance" => Body(Self, tail) with { MethodInstance = null },
            "instance method" => Body(Self with { IsStatic = false }, tail),
            "NoInlining" => Body(Self with { IsNoInlining = true }, tail),
            "Intrinsic" => Body(Self with { IsIntrinsic = true }, tail),
            "replaced by an intrinsic" => Body(Replaced, Arg(0), Arg(1), Call(Replaced), Op(CilOperation.Return)),
            "synchronized" => Body(Self with { IsSynchronized = true }, tail),
            "protected region" => Body(Self, tail) with
            {
                ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
            },
            "no tail call" => Body(Self, Arg(0), Arg(1), Call(Self), Int(1), Op(CilOperation.Add), Op(CilOperation.Return)),
            "calls another method" => Body(Self, Arg(0), Call(Other), Op(CilOperation.Return)),
            "other instantiation" => Body(Self, tail) with { MethodInstance = Instance(Self, Int32) },
            "suspends" => Body(Self, Arg(0), Arg(1), Call(Self) with { Suspends = true }, Op(CilOperation.Return)),
            "argument address passed" => Body(Self,
                Local(CilOperation.LoadArgumentAddress, 0), Call(Peek), Arg(1), Call(Self),
                Op(CilOperation.Return)),
            "local address stored" => Body(Self, [CliValueKind.I4, CliValueKind.ManagedAddress],
                Int(0), Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocalAddress, 0),
                Local(CilOperation.StoreLocal, 1), Arg(0), Arg(1), Call(Self), Op(CilOperation.Return)),
            "stack allocation" => Body(Self,
                Int(8), Op(CilOperation.LocalAllocate), Op(CilOperation.Pop), Arg(0), Arg(1), Call(Self), Op(CilOperation.Return)),
            "pinned local" => Body(Self, [CliValueKind.I4], tail) with { PinnedLocals = [0] },
            "other type cleared" => Cleared(Pair, Declaring),
            "local read first" => Body(Self, [CliValueKind.I4],
                Local(CilOperation.LoadLocal, 0), Arg(1), Call(Self), Op(CilOperation.Return)),
            "unreachable" => Body(Self, Int(0), Op(CilOperation.Return), Arg(0), Arg(1), Call(Self), Op(CilOperation.Return)),
            "converted argument" => Body(Method(0x06000003, CliValueKind.I4, CliValueKind.NativeInt),
                Int(0), Call(Method(0x06000003, CliValueKind.I4, CliValueKind.NativeInt)), Op(CilOperation.Return)),
            _ => Body(Self, tail),
        };

        var looper = Looper(enabled: shape != "disabled");

        Assert.Same(body, looper.Rewrite(body));
    }

    [Fact]
    public void RequiresItsCollaboratorsAndABody()
    {
        var program = new Program();
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var addresses = new FrameAddressEscapeDetector(new StackValueOriginAnalysis(), new FrameAddressUseClassifier());
        var reads = new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader()));
        var unchanged = new UnchangedTailArgumentFinder(new StackEffectResolver(new Calls()));

        Assert.Throws<ArgumentNullException>(() => new SelfTailCallLooper(null!, stacks, new SelfTailCallFinder(new Calls()), addresses, reads, unchanged, new Intrinsics(), true));
        Assert.Throws<ArgumentNullException>(() => new SelfTailCallLooper(graphs, null!, new SelfTailCallFinder(new Calls()), addresses, reads, unchanged, new Intrinsics(), true));
        Assert.Throws<ArgumentNullException>(() => new SelfTailCallLooper(graphs, stacks, null!, addresses, reads, unchanged, new Intrinsics(), true));
        Assert.Throws<ArgumentNullException>(() => new SelfTailCallLooper(graphs, stacks, new SelfTailCallFinder(new Calls()), null!, reads, unchanged, new Intrinsics(), true));
        Assert.Throws<ArgumentNullException>(() => new SelfTailCallLooper(graphs, stacks, new SelfTailCallFinder(new Calls()), addresses, null!, unchanged, new Intrinsics(), true));
        Assert.Throws<ArgumentNullException>(() => new SelfTailCallLooper(graphs, stacks, new SelfTailCallFinder(new Calls()), addresses, reads, null!, new Intrinsics(), true));
        Assert.Throws<ArgumentNullException>(() => new SelfTailCallLooper(graphs, stacks, new SelfTailCallFinder(new Calls()), addresses, reads, unchanged, null!, true));
        Assert.Throws<ArgumentNullException>(() => Looper().Rewrite(null!));
    }

    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Named(Assembly, "System", "Int32", true);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", true);
    // Reads through an address it is given.
    private static readonly MethodDefinitionModel Peek = Method(0x06000004, CliValueKind.I4, CliValueKind.ManagedAddress);
    // A static method whose calls the registry replaces, with no [Intrinsic] of its own (as PackedSimd's stand-ins
    // inherit the attribute from their class).
    private static readonly MethodDefinitionModel Replaced = Method(0x06000006, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4);

    // An instruction on a 32-bit integer's type, as a local the method's signature leaves untyped has.
    private static CilInstruction Typed(CilOperation operation) =>
        new(0, 1, operation, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.I4)));

    // A struct local cleared through its address (initobj of the type given), then the tail call.
    private static CilMethodBody Cleared(CliTypeIdentity local, CliTypeIdentity cleared) =>
        Body(Self, [CliValueKind.ValueType],
            Local(CilOperation.LoadLocalAddress, 0), new(0, 1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(cleared)),
            Arg(0), Arg(1), Call(Self), Op(CilOperation.Return)) with
        { LocalSignatureTypes = [local] };

    // Its calls resolve to their operand's method; the stack effects know every method but Other, as an indirect call
    // or a call nothing resolves is unknown to them.
    private static SelfTailCallLooper Looper(bool enabled = true)
    {
        var program = new Program();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new SelfTailCallFinder(new Calls()), new FrameAddressEscapeDetector(new StackValueOriginAnalysis(), new FrameAddressUseClassifier()), new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())),
            new UnchangedTailArgumentFinder(new StackEffectResolver(new Calls(unknown: Other))), new Intrinsics(), enabled);
    }

    private static MethodDefinitionModel Method(int token, CliValueKind returnType, params CliValueKind[] parameters) =>
        new(new(Assembly, token), new(Assembly, 0x02000001), "F", true, MethodSignatureModel.Create(returnType, parameters), 0);

    private static MethodInstanceModel Instance(MethodDefinitionModel method, params CliTypeIdentity[] methodArguments) =>
        new(method, Declaring, [.. methodArguments], method.Signature);

    private static CilMethodBody Body(MethodDefinitionModel method, params CilInstruction[] instructions) =>
        Body(method, [], instructions);

    // Numbers the instructions in order, a branch's operand naming the index of its target.
    private static CilMethodBody Body(MethodDefinitionModel method, ImmutableArray<CliValueKind> locals,
        params CilInstruction[] instructions) =>
        new(method, 4, locals,
            [.. instructions.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })])
        {
            MethodInstance = Instance(method),
        };

    private static CilInstruction Op(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static CilInstruction Arg(int index) => new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction StoreArg(int index) => new(0, 1, CilOperation.StoreArgument, new CilOperand.Index(index));

    // An instruction on an argument or a local.
    private static CilInstruction Local(CilOperation operation, int index) => new(0, 1, operation, new CilOperand.Index(index));

    private static CilInstruction Int(int value) => new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Branch(CilOperation operation, int target) => new(0, 1, operation, new CilOperand.BranchTarget(target));

    private static CilInstruction Call(MethodDefinitionModel method) =>
        new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(Instance(method)));

    private static string Shape(CilMethodBody body)
    {
        var indices = body.Instructions.Select(static (instruction, index) => (instruction.Offset, index))
            .ToDictionary(static pair => pair.Offset, static pair => pair.index);
        return string.Join(' ', body.Instructions.Select(instruction => instruction.Operand switch
        {
            CilOperand.Index index => $"{instruction.Operation}:{index.Value}",
            CilOperand.ConstantI4 constant => $"{instruction.Operation}:{constant.Value}",
            CilOperand.BranchTarget target => $"{instruction.Operation}@{indices[target.Offset]}",
            _ => instruction.Operation.ToString(),
        }));
    }

    // Replaced is the one method with an intrinsic.
    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.PackedSimdInstruction;
            return method == Replaced.Key;
        }
    }

    private sealed class Calls(MethodDefinitionModel? unknown = null) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method && method.Value.Definition != unknown ? method.Value : null;
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
