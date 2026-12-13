// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A local's or argument's address an instruction alone takes, pushed before a join (JoinedLocalAddresses), the one
// rule behind it (StackValueOrigins.SoleProducer), and the origins of a body a pass holds without its graph
// (MethodBodyValueOriginAnalysis).
public sealed class JoinedLocalAddressesTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CilOperand.TypeIdentity Element = new(Int32);

    [Fact]
    public void RejectsMissingInputs()
    {
        var body = Body(code => code.Op(CilOperation.LoadInt32, 0).Return());
        var origins = new CountingOrigins(new MethodBodyValueOriginAnalysis(
            new ControlFlowGraphBuilderFactory().Create(), Validator(), new StackValueOriginAnalysis()));
        var stacks = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty;

        Assert.Throws<ArgumentNullException>(() => new JoinedLocalAddresses(null!, stacks, origins));
        Assert.Throws<ArgumentNullException>(() => new JoinedLocalAddresses(body, null!, origins));
        Assert.Throws<ArgumentNullException>(() => new JoinedLocalAddresses(body, stacks, null!));
        Assert.Throws<ArgumentNullException>(() => new JoinedLocalAddressesFactory(null!));
        Assert.Throws<ArgumentNullException>(() => new MethodBodyValueOriginAnalysis(
            null!, Validator(), new StackValueOriginAnalysis()));
        Assert.Throws<ArgumentNullException>(() => new MethodBodyValueOriginAnalysis(
            new ControlFlowGraphBuilderFactory().Create(), null!, new StackValueOriginAnalysis()));
        Assert.Throws<ArgumentNullException>(() => new MethodBodyValueOriginAnalysis(
            new ControlFlowGraphBuilderFactory().Create(), Validator(), null!));
        Assert.Throws<ArgumentNullException>(() => new MethodBodyValueOriginAnalysis(
            new ControlFlowGraphBuilderFactory().Create(), Validator(), new StackValueOriginAnalysis()).Analyze(null!));
    }

    // x = arg0 ? 2 : 1 through x's address, pushed before the arms (as StackValueOriginAnalysisTests writes it): the
    // store alone takes the address, while the arms' constants meet at the join.
    [Fact]
    public void TheSoleProducerIsTheOneWhoseOnlyConsumerIsTheInstruction()
    {
        var origins = new MethodBodyValueOriginAnalysis(new ControlFlowGraphBuilderFactory().Create(), Validator(),
            new StackValueOriginAnalysis()).Analyze(Conditional());

        Assert.Equal(0, origins.SoleProducer(6, 0));
        Assert.Null(origins.SoleProducer(6, 1));
        Assert.Null(origins.SoleProducer(2, 0));
        // A producer whose one consumer is another instruction is not this one's alone.
        Assert.Null((origins with { Consumers = origins.Consumers.ToImmutableDictionary().SetItem(0, [7]) })
            .SoleProducer(6, 0));
        // Nor is one whose values also go to a second consumer.
        Assert.Null((origins with { Consumers = origins.Consumers.ToImmutableDictionary().SetItem(0, [6, 7]) })
            .SoleProducer(6, 0));
    }

    // The address the store takes is x's, found across the join, and the body is analyzed once for both questions.
    [Fact]
    public void AnAddressPushedBeforeAJoinIsFoundOnce()
    {
        var body = Conditional();
        var origins = new CountingOrigins(new MethodBodyValueOriginAnalysis(
            new ControlFlowGraphBuilderFactory().Create(), Validator(), new StackValueOriginAnalysis()));
        var addresses = new JoinedLocalAddressesFactory(origins).Create(body, Stacks(body));

        Assert.Equal(0, addresses.Producer(6, 0));
        Assert.Equal(0, addresses.Producer(6, 0));
        // The value slot above it is no address.
        Assert.Null(addresses.Producer(6, 1));
        Assert.Equal(1, origins.Analyses);
    }

    // The gates before any analysis: a body that takes no address, a slot that holds no address, a slot past the
    // stack, and an instruction without an entry stack; then a sole producer that pushes no local's address.
    [Fact]
    public void OnlyAnAddressSlotOfABodyThatTakesAddressesIsAnalyzed()
    {
        var body = Conditional();
        var stacks = Stacks(body);
        var unaddressed = body with
        {
            Instructions = body.Instructions.SetItem(0, body.Instructions[0] with
            {
                Operation = CilOperation.LoadArgument,
                Operand = new CilOperand.Index(0),
            }),
        };
        var origins = new CountingOrigins(
            new GivenOrigins(Origins(body.Instructions.Length, consumer: 6, producer: 0)));

        Assert.Null(new JoinedLocalAddresses(unaddressed, stacks, origins).Producer(6, 0));
        var addresses = new JoinedLocalAddresses(body, stacks, origins);
        Assert.Null(addresses.Producer(6, 1));
        Assert.Null(addresses.Producer(6, 2));
        Assert.Null(addresses.Producer(6, -1));
        Assert.Null(new JoinedLocalAddresses(body, stacks.Remove(body.Instructions[6].Offset), origins).Producer(6, 0));
        Assert.Equal(0, origins.Analyses);

        // An argument's address, by ldarga, is found as a local's is.
        var argumentAddress = body with
        {
            Instructions = body.Instructions.SetItem(0, body.Instructions[0] with
            {
                Operation = CilOperation.LoadArgumentAddress,
            }),
        };
        Assert.Equal(0, new JoinedLocalAddresses(argumentAddress, stacks, origins).Producer(6, 0));
        Assert.Equal(1, origins.Analyses);

        var pushedByOther = new CountingOrigins(
            new GivenOrigins(Origins(body.Instructions.Length, consumer: 6, producer: 1)));
        Assert.Null(new JoinedLocalAddresses(body, stacks, pushedByOther).Producer(6, 0));
        Assert.Equal(1, pushedByOther.Analyses);
    }

    // ldloca 0; ldarg 0; brtrue two; ldc.i4 1; br join; two: ldc.i4 2; join: stobj int32; ldc.i4 0; ret.
    private static CilMethodBody Conditional() =>
        Body(code => code.Local(CilOperation.LoadLocalAddress, 0).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "two").Op(CilOperation.LoadInt32, 1).Branch(CilOperation.Branch, "join")
            .Label("two").Op(CilOperation.LoadInt32, 2).Label("join").Op(CilOperation.StoreObject, Element)
            .Op(CilOperation.LoadInt32, 0).Return());

    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            new MethodSignatureModel(Int32, [Int32]), 1);
        return new CilMethodBody(method, 8, [CliValueKind.I4], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Int32],
        };
    }

    private static ImmutableDictionary<int, ImmutableArray<CliValueKind>> Stacks(CilMethodBody body) =>
        Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body)).InstructionEntryStacks;

    // The consumer's bottom slot holds the producer's value, which the consumer alone takes.
    private static StackValueOrigins Origins(int count, int consumer, int producer) => new(
        [.. Enumerable.Range(0, count).Select(index => index == consumer ? ImmutableArray.Create(producer, -1) : [])],
        ImmutableDictionary<int, ImmutableHashSet<int>>.Empty.Add(producer, [consumer]),
        new HashSet<int>());

    private static ITypedStackValidator Validator()
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    private sealed class GivenOrigins(StackValueOrigins origins) : IMethodBodyValueOriginAnalysis
    {
        public StackValueOrigins Analyze(CilMethodBody body) => origins;
    }

    private sealed class CountingOrigins(IMethodBodyValueOriginAnalysis inner) : IMethodBodyValueOriginAnalysis
    {
        public int Analyses { get; private set; }

        public StackValueOrigins Analyze(CilMethodBody body)
        {
            Analyses++;
            return inner.Analyze(body);
        }
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
