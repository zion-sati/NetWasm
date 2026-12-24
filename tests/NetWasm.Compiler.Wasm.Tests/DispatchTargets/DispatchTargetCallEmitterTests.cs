// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

public sealed class DispatchTargetCallEmitterTests
{
    private const uint Function = 80;

    // The receiver, the arguments, the target's function, then the result in the call's stack slot.
    [Theory]
    [InlineData(CliValueKind.Void)]
    [InlineData(CliValueKind.I8)]
    public void ATargetIsCalledWithTheReceiverAndTheArguments(CliValueKind result)
    {
        var target = new DispatchTargetModel(Reference("Derived"),
            Method(0x06000031, Reference("Base"), MethodSignatureModel.Create(result, CliValueKind.I4, CliValueKind.F8)));
        var request = Request(target.Method, [CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.F8], 3, argumentBase: 1);
        var (code, arguments) = Emit(request, target, new RecordingLayoutProvider());

        Assert.Equal(
        [
            $"get {ReceiverLocal}", $"get {Slot(request, 2, CliValueKind.I4)}", $"get {Slot(request, 3, CliValueKind.F8)}", Op(WasmOpcodes.Call),
            .. result == CliValueKind.Void ? Array.Empty<string>() : [$"set {Slot(request, 1, result)}"],
        ], Describe(code));
        var call = code.Single(static item => item.Opcode == WasmOpcodes.Call);
        Assert.Equal(Function, call.Operand.UnsignedValue);
        Assert.Equal(9, call.CallSite);
        Assert.Equal([CliValueKind.I4, CliValueKind.F8], arguments.Parameters.Select(static type => type!.StackKind));
        Assert.Equal([1, 2], arguments.Positions);
    }

    // A static target takes the receiver as its first declared parameter, so the first argument fills the second.
    [Fact]
    public void AStaticTargetDeclaresTheReceiver()
    {
        var target = new DispatchTargetModel(Reference("Derived"), Method(0x06000031, Reference("Helper"),
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference, CliValueKind.I8), isStatic: true));

        var (_, arguments) = Emit(Request(target.Method, [CliValueKind.ManagedReference, CliValueKind.I8], 2), target, new RecordingLayoutProvider());

        Assert.Equal(CliValueKind.I8, Assert.Single(arguments.Parameters)!.StackKind);
    }

    // Only a value type's own method takes the payload's address: a method it inherits takes the box.
    [Theory]
    [InlineData(WasmTarget.Wasm32, true, true, true)]
    [InlineData(WasmTarget.Wasm64, true, true, true)]
    [InlineData(WasmTarget.Wasm32, true, false, false)]
    [InlineData(WasmTarget.Wasm32, false, false, false)]
    public void AValueTypesMethodTakesThePayloadOfItsBox(WasmTarget wasm, bool valueReceiver, bool valueMethod, bool unboxes)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(wasm));
        var target = new DispatchTargetModel(valueReceiver ? Value("Number") : Reference("Derived"),
            Method(0x06000031, valueMethod ? Value("Number") : Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void)));

        var (code, _) = Emit(Request(target.Method, [CliValueKind.ManagedReference], 1), target, layouts);

        var payload = wasm == WasmTarget.Wasm64
            ? new[] { $"i64 {layouts.Target.ObjectHeaderSize}", Op(WasmOpcodes.I64Add) }
            : [$"i32 {layouts.Target.ObjectHeaderSize}", Op(WasmOpcodes.I32Add)];
        Assert.Equal([$"get {ReceiverLocal}", .. unboxes ? payload : [], Op(WasmOpcodes.Call)], Describe(code));
    }

    // The target's signature chooses the convention, which takes the value frame's address and where the results go.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReturnedValueGoesThroughItsConvention(bool lanes)
    {
        var layouts = new RecordingLayoutProvider();
        var returned = Value("Pair");
        var target = new DispatchTargetModel(Reference("Derived"), Method(0x06000031, Reference("Base"), new MethodSignatureModel(returned, [])));
        var request = Request(target.Method, [CliValueKind.ManagedReference], 1, context: ValueContext(24, lanes));
        var results = new Results();
        var code = new RecordingInstructionWriter();

        Emitter(layouts, new Arguments(), results).Emit(Call(request, returnsValue: true, returnOffset: 24), target, code,
            Functions((target.Method, Function)));

        Assert.Equal([$"get {request.Instruction.Context.ValueFrame}", "i32 24", Op(WasmOpcodes.I32Add), $"get {ReceiverLocal}", Op(WasmOpcodes.Call)],
            Written(code));
        Assert.Equal(returned, results.Returned);
        Assert.Equal(new(request.Instruction.Context.StructResultLocals, request.Instruction.Context.VectorScratch, lanes), results.Site);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var method = Method(0x06000031, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));
        var target = new DispatchTargetModel(Reference("Base"), method);
        var emitter = Emitter(new RecordingLayoutProvider(), new Arguments(), new Results());
        var call = Call(Request(method, [CliValueKind.ManagedReference], 1));
        var code = new RecordingInstructionWriter();
        var functions = Functions((method, Function));

        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, target, code, functions));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(call, null!, code, functions));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(call, target, null!, functions));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(call, target, code, null!));
    }

    private static (IReadOnlyList<WasmInstruction> Code, Arguments Arguments) Emit(
        CallEmissionRequest request, DispatchTargetModel target, RecordingLayoutProvider layouts)
    {
        var arguments = new Arguments();
        var code = new RecordingInstructionWriter();
        Emitter(layouts, arguments, new Results()).Emit(Call(request), target, code, Functions((target.Method, Function)));
        return (code.ToInstructions(), arguments);
    }

    private static DispatchTargetCallEmitter Emitter(RecordingLayoutProvider layouts, Arguments arguments, Results results) => new(
        layouts, layouts, CreateAddressInstructions(layouts), CreateValueFrameAddresses(layouts), arguments, results);

    private sealed class Arguments : IValueTypeArgumentConventionFactory, IValueTypeArgumentConvention
    {
        public List<CliTypeIdentity?> Parameters { get; } = [];
        public List<int> Positions { get; } = [];

        public IValueTypeArgumentConvention Create(CliTypeIdentity? parameterType)
        {
            Parameters.Add(parameterType);
            return this;
        }

        public void Emit(IWasmInstructionWriter code, Action<IWasmInstructionWriter> emitValue, ValueTypeArgument argument)
        {
            Assert.Equal(0, argument.Call);
            Positions.Add(argument.Position);
            emitValue(code);
        }
    }

    private sealed class Results : IValueTypeResultConventionFactory, IValueTypeResultConvention
    {
        public CliTypeIdentity? Returned { get; private set; }
        public ValueTypeResultSite? Site { get; private set; }
        public System.Collections.Immutable.ImmutableArray<CliValueKind> FieldLocalKinds => [];

        public IValueTypeResultConvention Create(CliTypeIdentity returnType)
        {
            Returned = returnType;
            return this;
        }

        public void Emit(IWasmInstructionWriter code, Action<IWasmInstructionWriter> emitDestination, ValueTypeResultSite site,
            Action<IWasmInstructionWriter> emitCall)
        {
            Site = site;
            emitDestination(code);
            emitCall(code);
        }
    }
}
