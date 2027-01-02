// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Tests.Evaluation;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

// The shared dispatch functions' code runs: the receiver's type id picks a target, which gets the function's parameters.
public sealed class SharedVirtualDispatchFunctionTests
{
    private const int Address = 64;
    private const uint Initializer = 700;
    private static readonly MethodSignatureModel OneArgument = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);

    // Type ids 10, 20 to 22, 30, 41 and 50 have targets 0 to 4; the ids around them have none.
    [Theory]
    [InlineData(10, 0)]
    [InlineData(20, 1)]
    [InlineData(22, 1)]
    [InlineData(30, 2)]
    [InlineData(41, 3)]
    [InlineData(50, 4)]
    [InlineData(9, null)]
    [InlineData(11, null)]
    [InlineData(19, null)]
    [InlineData(23, null)]
    [InlineData(40, null)]
    [InlineData(51, null)]
    public void TheReceiversTypeIdPicksItsTarget(int typeId, int? target)
    {
        var targets = Enumerable.Range(0, 5).Select(index => Target(index, Reference($"Receiver{index}"))).ToArray();
        var fixture = new Fixture(targets)
        {
            Cases = [new(targets[0], Numbers.Type(10), Numbers.Type(10)), new(targets[1], Numbers.Type(20), Numbers.Type(22)), new(targets[2], Numbers.Type(30), Numbers.Type(30)), new(targets[3], Numbers.Type(41), Numbers.Type(41)), new(targets[4], Numbers.Type(50), Numbers.Type(50))],
        };

        fixture.Run(typeId, Address, 5);

        Assert.Equal(target is { } index ? $"{index}({Address}, 5)" : $"throw {(int)ManagedExceptionKind.DispatchMiss}", fixture.Ran);
        Assert.Equal((true, true), fixture.Exhaustive);
    }

    // A receiver no case names runs the fallback; without cases every receiver does.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnyOtherReceiverRunsTheFallback(bool hasCases)
    {
        var targets = new[] { Target(0, Reference("Receiver")), Target(1, Reference("Object")) };
        var fixture = new Fixture(targets) { Cases = hasCases ? [new(targets[0], Numbers.Type(10), Numbers.Type(10))] : [], Fallback = targets[1] };

        fixture.Run(12, Address, 5);

        Assert.Equal($"1({Address}, 5)", fixture.Ran);
    }

    // A method a value type declares takes the payload's address, which its alignment places; one a boxed value inherits
    // takes the object.
    [Theory]
    [InlineData(WasmTarget.Wasm32, true, 4, 4)]
    [InlineData(WasmTarget.Wasm64, true, 16, 16)]
    [InlineData(WasmTarget.Wasm32, false, 4, 0)]
    public void AValueTypesOwnMethodTakesThePayload(WasmTarget target, bool own, int alignment, int offset)
    {
        var receiver = Value("Receiver");
        var method = Method(0x06000100, own ? receiver : Reference("Base"), OneArgument);
        var called = new DispatchTargetModel(receiver, method);
        var fixture = new Fixture([called], target, alignment) { Cases = [new(called, Numbers.Type(10), Numbers.Type(10))] };

        fixture.Run(10, Address, 5);

        Assert.Equal($"0({Address + offset}, 5)", fixture.Ran);
    }

    // The buffer of a value type returned through one comes before the receiver; a pair returned in results has none.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReturnBufferComesBeforeTheReceiver(bool buffer)
    {
        var signature = new MethodSignatureModel(buffer ? Value("Big") : Pair, []);
        var target = new DispatchTargetModel(Reference("Receiver"), Method(0x06000100, Reference("Receiver"), signature));
        var fixture = new Fixture([target]) { Cases = [new(target, Numbers.Type(10), Numbers.Type(10))], Declaration = Method(0x06000099, Reference("Base"), signature) };

        if (buffer) fixture.Run(10, 512, Address);
        else fixture.Run(10, Address);

        Assert.Equal(buffer ? $"0(512, {Address})" : $"0({Address})", fixture.Ran);
    }

    [Fact]
    public void ATargetsTypeIsInitializedBeforeItRuns()
    {
        var target = Target(0, Reference("Receiver"));
        var fixture = new Fixture([target]) { Cases = [new(target, Numbers.Type(10), Numbers.Type(10))], Initializes = true };

        fixture.Run(10, Address, 5);

        Assert.Equal($"initialize, 0({Address}, 5)", fixture.Ran);
        Assert.Equal(new(target.Method.Definition.DeclaringType, target.Method.DeclaringType, fixture.Guards, IsMethodInvocation: true),
            fixture.Initialized);
    }

    [Fact]
    public void EachDispatchIsAFunctionInOrder()
    {
        var first = new SharedVirtualDispatchPlan(Method(0x06000011, Reference("A"), OneArgument), []);
        var second = new SharedVirtualDispatchPlan(Method(0x06000012, Reference("B"), MethodSignatureModel.Create(CliValueKind.Void)), []);
        var types = new ManagedMethodFunctionTypeResolver();
        var bodies = new Bodies();
        var functions = new List<WasmFunctionDefinition>();
        var guards = Lookups.Of(ImmutableDictionary<string, StaticInitializerGuard>.Empty);
        var indices = CreateFunctionIndexResolver();
        var appender = new SharedVirtualDispatchFunctionAppender(bodies, types);

        appender.Append(functions, [first, second], guards, indices);

        Assert.Equal([$"virtual.dispatch<{first.Declaration.CanonicalName}>", $"virtual.dispatch<{second.Declaration.CanonicalName}>"],
            functions.Select(function => function.Name));
        Assert.Equal([types.Resolve(first.Declaration).Result, types.Resolve(second.Declaration).Result],
            functions.Select(function => function.Type.Result));
        Assert.Equal([2, 1], functions.Select(function => function.Type.Parameters.Length));
        Assert.Equal([(byte)1, (byte)2], functions.Select(function => function.Body.Single()));
        Assert.Equal([first, second], bodies.Dispatches);
        Assert.Throws<ArgumentNullException>(() => appender.Append(null!, [], guards, indices));
        Assert.Throws<ArgumentNullException>(() => appender.Append(functions, [], null!, indices));
        Assert.Throws<ArgumentNullException>(() => appender.Append(functions, [], guards, null!));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var fixture = new Fixture([]);
        var plan = new SharedVirtualDispatchPlan(fixture.Declaration, []);
        Assert.Throws<ArgumentNullException>(() => fixture.Emitter().Emit(null!, fixture.Guards, CreateFunctionIndexResolver()));
        Assert.Throws<ArgumentNullException>(() => fixture.Emitter().Emit(plan, null!, CreateFunctionIndexResolver()));
        Assert.Throws<ArgumentNullException>(() => fixture.Emitter().Emit(plan, fixture.Guards, null!));
    }

    private static DispatchTargetModel Target(int index, CliTypeIdentity receiver) =>
        new(receiver, Method(0x06000100 + index, receiver, OneArgument));

    private sealed class Fixture(DispatchTargetModel[] targets, WasmTarget target = WasmTarget.Wasm32, int alignment = 4) :
        IVirtualDispatchEmissionPlanBuilder, IVirtualDispatchCasePlanner, IMethodInitializationTriggerClassifier, IStaticInitializationEmitter
    {
        private readonly DelegateEmitterTestSupport.RecordingWriterFactory _writers = new();
        private readonly List<string> _ran = [];

        public ImmutableArray<VirtualDispatchCase> Cases { get; init; } = [];
        public DispatchTargetModel? Fallback { get; init; }
        public bool Initializes { get; init; }
        public MethodInstanceModel Declaration { get; init; } = Method(0x06000099, Reference("Base"), OneArgument);
        public IEntryLookup<string, StaticInitializerGuard> Guards { get; } =
            Lookups.Of(ImmutableDictionary<string, StaticInitializerGuard>.Empty);
        public StaticInitializationEmissionRequest? Initialized { get; private set; }
        public (bool Plan, bool Cases) Exhaustive { get; private set; }
        public string Ran => string.Join(", ", _ran);

        public SharedVirtualDispatchFunctionEmitter Emitter()
        {
            var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
            var shapes = new FieldArguments.PairShapes();
            return new(layouts, new DelegateEmitterTestSupport.FixedValueLayoutProvider(alignment),
                new ManagedMethodFunctionTypeResolver(shapes), this, this, new ThrowingCall(), this, this, _writers, shapes);
        }

        public void Run(int typeId, params int[] parameters)
        {
            Emitter().Emit(new(Declaration, [.. targets]), Guards,
                Functions([.. targets.Select((called, index) => (called.Method, (uint)index))]));
            var code = _writers.Instructions.ToInstructions();
            // The last instruction ends the function.
            Assert.Equal(WasmOpcodes.End, code[^1].Opcode);
            var evaluator = new WasmEvaluator(code[..^1]) { Call = Called };
            evaluator.Write32(Address, typeId);
            for (var index = 0; index < parameters.Length; index++) evaluator.SetAddress(index, parameters[index]);

            evaluator.Run();

            Assert.True(evaluator.Returned || evaluator.Stopped);

            void Called(uint function, WasmEvaluator run)
            {
                if (function == Initializer)
                {
                    _ran.Add("initialize");
                    return;
                }
                if (function == ThrowingCall.Function)
                {
                    _ran.Add($"throw {run.PopI32()}");
                    return;
                }
                var arguments = Enumerable.Range(0, parameters.Length).Select(_ => run.PopI32()).Reverse().ToArray();
                _ran.Add($"{function}({string.Join(", ", arguments)})");
            }
        }

        public VirtualDispatchEmissionPlan Build(MethodInstanceModel declaration, ImmutableArray<DispatchTargetModel> receivers, bool exhaustive)
        {
            Assert.Same(Declaration, declaration);
            Assert.Equal<DispatchTargetModel>(targets, receivers);
            Exhaustive = (exhaustive, false);
            return new([.. targets.Where(called => called != Fallback)], Fallback);
        }

        public ImmutableArray<VirtualDispatchCase> Plan(ImmutableArray<DispatchTargetModel> checkedTargets,
            ImmutableArray<DispatchTargetModel> receivers, bool exhaustive)
        {
            Assert.Equal(targets.Where(called => called != Fallback), checkedTargets);
            Assert.Equal<DispatchTargetModel>(targets, receivers);
            Exhaustive = (Exhaustive.Plan, exhaustive);
            return Cases;
        }

        public bool Classify(MethodDefinitionModel method) => Initializes;

        public void Emit(StaticInitializationEmissionRequest request, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
        {
            Initialized = request;
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(Initializer)));
        }
    }

    private sealed class Bodies : ISharedVirtualDispatchFunctionEmitter
    {
        public List<SharedVirtualDispatchPlan> Dispatches { get; } = [];

        public byte[] Emit(SharedVirtualDispatchPlan dispatch, IEntryLookup<string, StaticInitializerGuard> staticInitializerGuards,
            IFunctionIndexResolver functionIndices)
        {
            Dispatches.Add(dispatch);
            return [(byte)Dispatches.Count];
        }
    }
}
