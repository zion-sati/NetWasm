// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Where a body's stack values come from and go to, across joins (StackValueOriginAnalysis).
public sealed class StackValueOriginAnalysisTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CilOperand.TypeIdentity Element = new(Int32);
    private static readonly MethodDefinitionModel Opaque = new(new(Assembly, 0x06000009), new(Assembly, 0x02000100), "Opaque",
        true, MethodSignatureModel.Create(CliValueKind.Void), 1);
    private static readonly MethodDefinitionModel Twice = new(new(Assembly, 0x0600000A), new(Assembly, 0x02000100), "Twice",
        true, new MethodSignatureModel(Int32, [Int32]), 1);
    private static readonly MethodInstanceModel TwiceInstance = new(Twice,
        CliTypeIdentity.Named(Assembly, "Fixture", "Program", isValueType: false), [], new MethodSignatureModel(Int32, [Int32]));

    [Fact]
    public void RejectsAMissingGraph() =>
        Assert.Throws<ArgumentNullException>(() => new StackValueOriginAnalysis().Analyze(null!));

    // arg0 + 1, returned: each value's producer and its one consumer.
    [Fact]
    public void AValuePushedInItsBlockIsTakenByItsConsumer()
    {
        var origins = Analyze(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
            .Return());

        Assert.Equal(0, origins.Producer(2, 0));
        Assert.Equal(1, origins.Producer(2, 1));
        Assert.Equal(2, origins.Producer(3, 0));
        Assert.Equal([2], origins.ConsumersOf(0)!);
        Assert.Equal([3], origins.ConsumersOf(2)!);
    }

    // x = arg0 ? 2 : 1 through x's address, pushed before the arms: the address reaches the store from its producer on
    // both paths, while the arms' constants meet at the join and escape.
    [Fact]
    public void AValueUnderABranchsArmsReachesTheJoinFromItsProducer()
    {
        var origins = Analyze(code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "two").Op(CilOperation.LoadInt32, 1).Branch(CilOperation.Branch, "join")
            .Label("two").Op(CilOperation.LoadInt32, 2).Label("join").Op(CilOperation.StoreObject, Element)
            .Op(CilOperation.LoadInt32, 0).Return());

        Assert.Equal(0, origins.Producer(6, 0));
        Assert.Null(origins.Producer(6, 1));
        Assert.Equal([6], origins.ConsumersOf(0)!);
        Assert.Equal([2], origins.ConsumersOf(1)!);
        Assert.Null(origins.ConsumersOf(3));
        Assert.Null(origins.ConsumersOf(5));
    }

    // The address is read on either path: both reads take it.
    [Fact]
    public void AValueTakenOnTwoPathsHasBothConsumers()
    {
        var origins = Analyze(code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "other").Op(CilOperation.LoadObject, Element).Return()
            .Label("other").Op(CilOperation.LoadObject, Element).Return());

        Assert.Equal(0, origins.Producer(5, 0));
        Assert.Equal([3, 5], origins.ConsumersOf(0)!.Order());
    }

    // Each arm pushes its own address: the read at the join has no one producer, and both addresses escape.
    [Fact]
    public void ValuesFromTwoProducersMeetingAtAJoinEscape()
    {
        var origins = Analyze(code => code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
            .Local(CilOperation.LoadLocalAddress, 0).Branch(CilOperation.Branch, "join")
            .Label("other").Local(CilOperation.LoadLocalAddress, 0).Label("join").Op(CilOperation.LoadObject, Element).Return());

        Assert.Null(origins.Producer(5, 0));
        Assert.Null(origins.ConsumersOf(2));
        Assert.Null(origins.ConsumersOf(4));
    }

    // A path that throws drops the address under its exception without taking it; a value only a throw drops has no
    // consumer at all.
    [Fact]
    public void AThrowDropsTheValuesUnderItsException()
    {
        var origins = Analyze(code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "throw").Op(CilOperation.LoadInt32, 7).Op(CilOperation.StoreObject, Element)
            .Op(CilOperation.LoadInt32, 0).Return()
            .Label("throw").Op(CilOperation.LoadInt32, 9).Op(CilOperation.LoadNull).Op(CilOperation.Throw));

        Assert.Equal([4], origins.ConsumersOf(0)!);
        Assert.Equal([9], origins.ConsumersOf(8)!);
        Assert.Empty(origins.ConsumersOf(7)!);
    }

    // A call whose callee is not resolved has no known pushes: the values it passes escape, and what it leaves has no
    // producer.
    [Fact]
    public void AnInstructionWithAnUnknownEffectLetsTheValuesItPassesEscape()
    {
        var origins = Analyze(code => code.Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.Call, new CilOperand.Entity(Opaque.Key)).Op(CilOperation.LoadObject, Element).Return());

        Assert.Null(origins.ConsumersOf(0));
        Assert.Null(origins.Producer(2, 0));
    }

    // A call whose method instance gives its signature takes its argument and pushes its result.
    [Fact]
    public void ACallOfAKnownSignatureTakesItsArgumentAndPushesItsResult()
    {
        var origins = Analyze(code => code.Local(CilOperation.LoadArgument, 0)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(TwiceInstance)).Return());

        Assert.Equal([1], origins.ConsumersOf(0)!);
        Assert.Equal(1, origins.Producer(2, 0));
    }

    // A finally handler, which no branch enters, starts with nothing (a leave and an endfinally end with an empty stack).
    [Fact]
    public void AFinallyHandlerStartsWithNothing()
    {
        var origins = Analyze(code => code.Op(CilOperation.Nop).Branch(CilOperation.Leave, "after")
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Op(CilOperation.EndFinally)
            .Label("after").Op(CilOperation.LoadInt32, 0).Return(),
            [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 3, null, null)]);

        Assert.Equal(2, origins.Producer(3, 0));
        Assert.Equal([3], origins.ConsumersOf(2)!);
        Assert.Equal([6], origins.ConsumersOf(5)!);
    }

    // A loop at a finally handler's first instruction: a leave enters the handler too, so its values are followed.
    [Fact]
    public void AHandlerABranchEntersIsFollowed()
    {
        var origins = Analyze(code => code.Op(CilOperation.Nop).Branch(CilOperation.Leave, "after")
            .Label("head").Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "head").Op(CilOperation.EndFinally)
            .Label("after").Op(CilOperation.LoadInt32, 0).Return(),
            [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 5, null, null)]);

        Assert.Equal(2, origins.Producer(3, 0));
        Assert.Equal([3], origins.ConsumersOf(2)!);
        Assert.Equal([5], origins.ConsumersOf(4)!);
    }

    // A loop at a catch handler's first instruction: the handler starts with the exception a throw brings or with the
    // value the branch brings, so the value has no consumers to tell.
    [Fact]
    public void AValueABranchBringsToAHandlersStartEscapes()
    {
        var origins = Analyze(code => code.Op(CilOperation.Nop).Branch(CilOperation.Leave, "after")
            .Label("head").Op(CilOperation.Pop).Op(CilOperation.LoadNull).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "head").Op(CilOperation.Pop).Branch(CilOperation.Leave, "after")
            .Label("after").Op(CilOperation.LoadInt32, 0).Return(),
            [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 2, 2, 6, new(Assembly, 0x02000002), null)]);

        Assert.Null(origins.Producer(2, 0));
        Assert.Null(origins.ConsumersOf(3));
        Assert.Equal([5], origins.ConsumersOf(4)!);
    }

    // A loop at the body's first instruction: its entry block is also a branch target, and starts with nothing.
    [Fact]
    public void TheEntryBlockStartsWithNothingWhenABranchEntersIt()
    {
        var origins = Analyze(code => code.Label("head").Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.Subtract).Local(CilOperation.StoreArgument, 0).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "head").Op(CilOperation.LoadInt32, 0).Return());

        Assert.Equal(6, origins.Producer(7, 0));
        Assert.Equal([2], origins.ConsumersOf(0)!);
    }

    // A prefix pushes nothing.
    [Fact]
    public void APrefixLeavesTheValuesUnderIt()
    {
        var origins = Analyze(code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Volatile)
            .Op(CilOperation.LoadObject, Element).Return());

        Assert.Equal(0, origins.Producer(2, 0));
        Assert.Equal([2], origins.ConsumersOf(0)!);
    }

    // A loop head reached first with one constant and then with another: its slot loses its producer, and the head is
    // read again, so what it returns has none either.
    [Fact]
    public void AJoinWhoseSlotLosesItsProducerIsReadAgain()
    {
        var origins = Analyze(code => code.Op(CilOperation.LoadInt32, 1).Label("head").Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfFalse, "exit").Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 2)
            .Branch(CilOperation.Branch, "head").Label("exit").Return());

        Assert.Null(origins.Producer(1, 0));
        Assert.Null(origins.Producer(6, 0));
        Assert.Null(origins.ConsumersOf(0));
        Assert.Null(origins.ConsumersOf(4));
    }

    // Code after a return that nothing branches to has no producers.
    [Fact]
    public void AnUnreachedInstructionHasNoProducer()
    {
        var origins = Analyze(code => code.Op(CilOperation.LoadInt32, 0).Return().Op(CilOperation.LoadInt32, 1).Return());

        Assert.Null(origins.Producer(3, 0));
    }

    private static StackValueOrigins Analyze(Func<CilBuilder, CilBuilder> write, CilExceptionRegion[]? regions = null)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            new MethodSignatureModel(Int32, [Int32]), 1);
        var body = new CilMethodBody(method, 8, [CliValueKind.I4], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Int32],
            ExceptionRegions = [.. regions ?? []],
        };
        var program = new Program();
        var validated = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        return new StackValueOriginAnalysis().Analyze(validated);
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => Opaque;
    }
}
