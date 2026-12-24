// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

// Each intrinsic target's emitter gets the boxed receiver's local, the arguments' and the result's, by the call's slots.
public sealed class DispatchIntrinsicEmitterTests
{
    private static readonly RecordingLayoutProvider Layouts = new(WasmTargetLayout.Wasm64);

    private static readonly DispatchTargetModel Target = new(Value("Number"),
        Method(0x06000031, Value("Number"), MethodSignatureModel.Create(CliValueKind.I4)));

    private static readonly CallEmissionRequest Request = DispatchFixtures.Request(
        Method(0x06000030, Reference("Base"), MethodSignatureModel.Create(CliValueKind.I4)),
        [CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference], 2, argumentBase: 1);

    private static readonly int Receiver = Slot(Request, 1, CliValueKind.ManagedReference, Layouts.Target);
    private static readonly int Argument = Slot(Request, 2, CliValueKind.ManagedReference, Layouts.Target);
    private static readonly int Result = Slot(Request, 1, CliValueKind.I4, Layouts.Target);
    private static readonly MethodEmissionContext Context = Request.Instruction.Context;
    private static readonly IFunctionIndexResolver Functions = CreateFunctionIndexResolver();

    [Fact]
    public void EqualsAndCompareToTakeBothBoxes()
    {
        var (equals, compare) = (new Recorder(), new Recorder());
        Emit(new EnumEqualsDispatchEmitter(Layouts, equals));
        Emit(new EnumCompareToDispatchEmitter(Layouts, compare));

        object?[] expected = [CliValueKind.ManagedReference, null, Receiver, Argument, Result, Context.ObjectTemporary, Context.NumericTemporaryI4,
            Context.ManagedThrowFunction];
        Assert.Equal(["Equals", .. expected], equals.Arguments);
        Assert.Equal(["CompareTo", .. expected], compare.Arguments);
    }

    [Fact]
    public void GetHashCodeTakesTheBox()
    {
        var recorder = new Recorder();
        Emit(new EnumHashCodeDispatchEmitter(Layouts, recorder));

        Assert.Equal([CliValueKind.ManagedReference, null, Receiver, Result, Context.NumericTemporaryI4, Context.NumericTemporaryI8,
            Context.ManagedThrowFunction], recorder.Arguments);
    }

    [Fact]
    public void HasFlagTakesBothBoxes()
    {
        var recorder = new Recorder();
        Emit(new EnumHasFlagDispatchEmitter(Layouts, recorder));

        Assert.Equal([Receiver, Argument, Result, Context.NumericTemporaryI4, Context.ManagedThrowFunction, CliValueKind.ManagedReference, null],
            recorder.Arguments);
    }

    // ToString and IConvertible's conversions run as calls of the target, unconstrained.
    [Fact]
    public void ToStringAndConvertRunAsCallsOfTheTarget()
    {
        var (text, convert) = (new Recorder(), new Recorder());
        Emit(new EnumToStringDispatchEmitter(Layouts, text));
        Emit(new EnumConvertDispatchEmitter(Layouts, convert));

        var call = new CallEmissionRequest(Request.Instruction, Target.Method, 1, 2);
        Assert.Equal(["ToString", new RuntimeIntrinsicEmissionRequest(call, RuntimeIntrinsic.EnumToString, null, Layouts.Target, Functions)],
            text.Arguments);
        Assert.Equal(["Convert", new RuntimeIntrinsicEmissionRequest(call, RuntimeIntrinsic.EnumConvert, null, Layouts.Target, Functions)],
            convert.Arguments);
    }

    // ValueType's own Equals and GetHashCode run as the call itself, on the box of the receiver's type.
    [Fact]
    public void ValueTypeMethodsRunOnTheReceiversType()
    {
        var (equals, hash) = (new Recorder(), new Recorder());
        Emit(new ValueTypeEqualsDispatchEmitter(Layouts, equals));
        Emit(new ValueTypeHashCodeDispatchEmitter(Layouts, hash));

        Assert.Equal([new RuntimeIntrinsicEmissionRequest(Request, RuntimeIntrinsic.ValueTypeEquals, Target.ReceiverType, Layouts.Target, Functions),
            Target.ReceiverType, CliValueKind.ManagedReference], equals.Arguments);
        Assert.Equal([new RuntimeIntrinsicEmissionRequest(Request, RuntimeIntrinsic.ValueTypeGetHashCode, Target.ReceiverType, Layouts.Target, Functions),
            Target.ReceiverType, CliValueKind.ManagedReference], hash.Arguments);
    }

    // An integer result goes to the call's slot; TypeCode itself is left in a temporary and returned as a value.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetTypeCodeReturnsTheEnumAsAValue(bool returnsValue)
    {
        var (codes, returns) = (new Recorder(), new Recorder());
        var target = !returnsValue ? Target : new(Target.ReceiverType,
            Method(0x06000032, Value("Number"), new MethodSignatureModel(Value("TypeCode"), [])));
        new EnumTypeCodeDispatchEmitter(Layouts, codes, returns).Emit(Request, target, new RecordingInstructionWriter(), Functions);

        var result = returnsValue ? Context.NumericTemporaryI4 : Result;
        Assert.Equal([Receiver, result, Context.NumericTemporaryI4, Context.ManagedThrowFunction, null, CliValueKind.ManagedReference], codes.Arguments);
        Assert.Equal(!returnsValue ? [] : [new RuntimeIntrinsicEmissionRequest(new(Request.Instruction, target.Method, 1, 2),
            RuntimeIntrinsic.EnumGetTypeCode, null, Layouts.Target, Functions), result], returns.Arguments);
    }

    [Fact]
    public void EachNeedsItsCollaboratorsAndInputs()
    {
        var recorder = new Recorder();
        Needs((layouts, emitter) => new EnumEqualsDispatchEmitter(layouts!, emitter!), needsTarget: false);
        Needs((layouts, emitter) => new EnumCompareToDispatchEmitter(layouts!, emitter!), needsTarget: false);
        Needs((layouts, emitter) => new EnumHashCodeDispatchEmitter(layouts!, emitter!), needsTarget: false);
        Needs((layouts, emitter) => new EnumHasFlagDispatchEmitter(layouts!, emitter!), needsTarget: false);
        Needs((layouts, emitter) => new EnumToStringDispatchEmitter(layouts!, emitter!), needsTarget: true);
        Needs((layouts, emitter) => new EnumConvertDispatchEmitter(layouts!, emitter!), needsTarget: true);
        Needs((layouts, emitter) => new ValueTypeEqualsDispatchEmitter(layouts!, emitter!), needsTarget: true);
        Needs((layouts, emitter) => new ValueTypeHashCodeDispatchEmitter(layouts!, emitter!), needsTarget: true);
        Needs((layouts, emitter) => new EnumTypeCodeDispatchEmitter(layouts!, emitter!, recorder), needsTarget: true);
        Assert.Throws<ArgumentNullException>(() => new EnumTypeCodeDispatchEmitter(Layouts, recorder, null!));
    }

    private static void Needs(Func<RecordingLayoutProvider?, Recorder?, IDispatchIntrinsicEmitter> create, bool needsTarget)
    {
        Assert.Throws<ArgumentNullException>(() => create(null, new()));
        Assert.Throws<ArgumentNullException>(() => create(Layouts, null));
        var emitter = create(Layouts, new());
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, Target, new RecordingInstructionWriter(), Functions));
        if (needsTarget)
            Assert.Throws<ArgumentNullException>(() => emitter.Emit(Request, null!, new RecordingInstructionWriter(), Functions));
    }

    private static void Emit(IDispatchIntrinsicEmitter emitter) =>
        emitter.Emit(Request, Target, new RecordingInstructionWriter(), Functions);

    // Records what an intrinsic's emitter is asked for.
    private sealed class Recorder : IEnumEqualsEmitter, IEnumCompareToEmitter, IEnumHashCodeEmitter, IEnumHasFlagEmitter, IEnumToStringEmitter,
        IEnumConvertEmitter, IEnumTypeCodeEmitter, IEnumValueReturnEmitter, IValueTypeEqualsEmitter, IValueTypeHashCodeEmitter
    {
        public object?[] Arguments { get; private set; } = [];

        public void EmitEquals(IWasmInstructionWriter code, CliValueKind leftKind, CliTypeIdentity? constrainedType, int left, int right,
            int result, int temporaryReference, int temporaryI4, OptionalFunctionIndex throwFunction) =>
            Arguments = ["Equals", leftKind, constrainedType, left, right, result, temporaryReference, temporaryI4, throwFunction];

        public void EmitCompareTo(IWasmInstructionWriter code, CliValueKind leftKind, CliTypeIdentity? constrainedType, int left, int right,
            int result, int temporaryReference, int temporaryI4, OptionalFunctionIndex throwFunction) =>
            Arguments = ["CompareTo", leftKind, constrainedType, left, right, result, temporaryReference, temporaryI4, throwFunction];

        public void EmitHashCode(IWasmInstructionWriter code, CliValueKind receiverKind, CliTypeIdentity? receiverType, int receiver, int result,
            int temporaryI4, int temporaryI8, OptionalFunctionIndex throwFunction) =>
            Arguments = [receiverKind, receiverType, receiver, result, temporaryI4, temporaryI8, throwFunction];

        public void EmitHasFlag(IWasmInstructionWriter code, int receiver, int flag, int result, int temporaryI4,
            OptionalFunctionIndex throwFunction, CliValueKind receiverKind = CliValueKind.ManagedReference, CliTypeIdentity? constrainedType = null) =>
            Arguments = [receiver, flag, result, temporaryI4, throwFunction, receiverKind, constrainedType];

        public void EmitTypeCode(IWasmInstructionWriter code, int receiver, int result, int temporaryI4, OptionalFunctionIndex throwFunction,
            CliTypeIdentity? constrainedType = null, CliValueKind receiverKind = CliValueKind.ManagedReference) =>
            Arguments = [receiver, result, temporaryI4, throwFunction, constrainedType, receiverKind];

        public void EmitToString(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code) => Arguments = ["ToString", request];

        public void EmitConvert(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code) => Arguments = ["Convert", request];

        public void Emit(IWasmInstructionWriter code, RuntimeIntrinsicEmissionRequest request, int valueLocal) => Arguments = [request, valueLocal];

        public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, CliTypeIdentity type, CliValueKind receiverKind) =>
            Arguments = [request, type, receiverKind];
    }
}
