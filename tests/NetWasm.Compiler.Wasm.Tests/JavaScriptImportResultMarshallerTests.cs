// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class JavaScriptImportResultMarshallerTests
{
    [Theory]
    [InlineData(CliValueKind.I4, false, WasmOpcodes.I32Load)]
    [InlineData(CliValueKind.I8, false, WasmOpcodes.I64Load)]
    [InlineData(CliValueKind.F4, false, WasmOpcodes.F32Load)]
    [InlineData(CliValueKind.F8, false, WasmOpcodes.F64Load)]
    [InlineData(CliValueKind.NativeInt, false, WasmOpcodes.I32Load)]
    [InlineData(CliValueKind.NativeInt, true, WasmOpcodes.I64Load)]
    public void ScalarEmitterLoadsEverySupportedResultAndReplacesArguments(
        CliValueKind result,
        bool memory64,
        byte expectedLoad)
    {
        var stack = new List<CliValueKind> { CliValueKind.I4, CliValueKind.I8 };
        var locals = new FixedStackLocalResolver(19);
        var code = new EmitterTestSupport.RecordingInstructionWriter();
        var target = memory64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32;
        IJavaScriptImportResultEmitter emitter =
            new[]
            {
                new ScalarJavaScriptImportResultMarshaller(
                    new RecordingLayoutProvider(target),
                    new FixedRuntimeImportResolver(23),
                    locals),
            }
            .Cast<IJavaScriptImportResultEmitter>()
            .Single();

        emitter.Emit(CreateRequest(result, stack, consumed: 2), code);

        Assert.Equal([result], stack);
        Assert.Equal((0, result), locals.Request);
        Assert.Contains(expectedLoad, code.ToArray());
        Assert.Contains(WasmOpcodes.Call, code.ToArray());
    }

    [Fact]
    public void ScalarVoidResultLeavesNoStackValueAndDoesNotResolveDestination()
    {
        var stack = new List<CliValueKind> { CliValueKind.I4 };
        var locals = new FixedStackLocalResolver(19);
        var code = new EmitterTestSupport.RecordingInstructionWriter();
        IJavaScriptImportResultEmitter emitter =
            new[]
            {
                new ScalarJavaScriptImportResultMarshaller(
                    new RecordingLayoutProvider(),
                    new FixedRuntimeImportResolver(23),
                    locals),
            }
            .Cast<IJavaScriptImportResultEmitter>()
            .Single();

        emitter.Emit(CreateRequest(CliValueKind.Void, stack, consumed: 1), code);

        Assert.Empty(stack);
        Assert.Null(locals.Request);
        Assert.DoesNotContain(WasmOpcodes.LocalSet, code.ToArray());
        Assert.Contains(WasmOpcodes.Call, code.ToArray());
    }

    [Fact]
    public void ScalarEmitterRejectsNonScalarResult()
    {
        IJavaScriptImportResultEmitter emitter =
            new[]
            {
                new ScalarJavaScriptImportResultMarshaller(
                    new RecordingLayoutProvider(),
                    new FixedRuntimeImportResolver(23),
                    new FixedStackLocalResolver(19)),
            }
            .Cast<IJavaScriptImportResultEmitter>()
            .Single();

        var exception = Assert.Throws<InvalidOperationException>(() => emitter.Emit(
            CreateRequest(CliValueKind.ManagedReference, [], consumed: 0),
            new EmitterTestSupport.RecordingInstructionWriter()));

        Assert.Equal("unsupported scalar host result type", exception.Message);
    }

    // Managed code's import result is allocated with the module's allocation
    // policy, allocate_object where the runtime inlines it; a generated function
    // has no policy and calls allocate.
    [Theory]
    [InlineData(false, false, 0, false)]
    [InlineData(true, false, 1, true)]
    [InlineData(true, true, 1, false)]
    public void HostObjectEmitterOwnsNullCallbackAndSubscriptionPaths(
        bool hasCallback,
        bool subscription,
        int expectedContextReleaseCount,
        bool inlineObjectAllocation)
    {
        var type = CliTypeIdentity.Named(
            new AssemblyIdentity("Tests"),
            "System.Runtime.InteropServices.JavaScript",
            subscription ? "JSSubscription" : "JSObject",
            isValueType: false);
        var stack = new List<CliValueKind> { CliValueKind.ManagedReference };
        var handles = new RecordingInteropHandleReleaser();
        var allocations = new RecordingAllocationResultValidator();
        var captures = new RecordingJavaScriptResultHandleCapturer();
        var addresses = new RecordingAddressInstructionEmitter();
        var functionIndices = new RecordingOptionalFunctionIndexValidator();
        var callback = hasCallback ? CreateCallback() : null;
        var target = inlineObjectAllocation
            ? CreateInteropTarget() with { ObjectAllocation = new(default, Inline: true) }
            : CreateInteropTarget();
        IJavaScriptImportResultEmitter emitter = new[]
        {
            new HostObjectJavaScriptImportResultMarshaller(
                new RecordingLayoutProvider(),
                new RecordingLayoutProvider(),
                new FixedRuntimeImportResolver(23),
                functionIndices,
                captures,
                new FixedStackLocalResolver(19),
                handles,
                allocations,
                addresses,
                new ObjectAllocationCallEmitter(addresses, new RuntimeImportCallEmitter(new FixedRuntimeImportResolver(23)))),
        }.Cast<IJavaScriptImportResultEmitter>().Single();

        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        emitter.Emit(CreateRequest(type, stack, consumed: 1, callback, target), writer);

        var code = writer.ToInstructions();
        var call = code.IndexOf(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(23)));
        Assert.Equal(
            inlineObjectAllocation
                ? WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0))
                : WasmInstruction.Constant(Numbers.Type(9), wide: false),
            code[call - 1]);
        Assert.Equal([CliValueKind.ManagedReference], stack);
        Assert.Equal(1, captures.Count);
        Assert.Equal(expectedContextReleaseCount, handles.ContextReleaseCount);
        Assert.Equal(0, handles.TargetReleaseCount);
        Assert.Equal(1, allocations.Count);
        Assert.Equal(hasCallback && subscription ? 6 : 4, addresses.Count);
        Assert.Single(functionIndices.Requests);
    }

    [Fact]
    public void StringEmitterCoordinatesEveryFocusedResultAction()
    {
        var type = CliTypeIdentity.Primitive(
            "string",
            CliValueKind.ManagedReference,
            isValueType: false);
        var stack = new List<CliValueKind> { CliValueKind.I4 };
        var handles = new RecordingInteropHandleReleaser();
        var allocations = new RecordingAllocationResultValidator();
        var captures = new RecordingJavaScriptResultHandleCapturer();
        var addresses = new RecordingAddressInstructionEmitter();
        var functionIndices = new RecordingOptionalFunctionIndexValidator();
        var lengths = new RecordingJavaScriptResultLengthValidator();
        var exceptions = new RecordingImplicitExceptionEmitter();
        IJavaScriptImportResultEmitter emitter = new[]
        {
            new StringJavaScriptImportResultMarshaller(
                new RecordingLayoutProvider(),
                new FixedRuntimeImportResolver(23),
                exceptions,
                functionIndices,
                captures,
                new FixedStackLocalResolver(19),
                lengths,
                handles,
                allocations,
                addresses),
        }.Cast<IJavaScriptImportResultEmitter>().Single();

        emitter.Emit(
            CreateRequest(type, stack, consumed: 1, null, CreateInteropTarget()),
            new EmitterTestSupport.RecordingInstructionWriter());

        Assert.Equal([CliValueKind.ManagedReference], stack);
        Assert.Equal(3, functionIndices.Requests.Count);
        Assert.Equal(1, captures.Count);
        Assert.Equal(1, lengths.Count);
        Assert.Equal(3, handles.TargetReleaseCount);
        Assert.Equal(1, allocations.Count);
        Assert.Equal(1, addresses.Count);
        Assert.Equal(
            [ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.JSException],
            exceptions.Kinds);
    }

    // A number array result is read as its staged block: the length 8 bytes after the address, both read from the
    // descriptor before the call's value frame is left, and the array built from the block (StagedValueArrayEmitter).
    [Theory]
    [InlineData(WasmTarget.Wasm32, 25, WasmOpcodes.I32Load)]
    [InlineData(WasmTarget.Wasm64, 27, WasmOpcodes.I64Load)]
    public void ByteArrayEmitterBuildsTheResultFromItsStagedBlock(WasmTarget target, int addressLocal, byte addressLoad)
    {
        var type = CliTypeIdentity.SzArray(
            CliTypeIdentity.Primitive("u1", CliValueKind.I4));
        var stack = new List<CliValueKind> { CliValueKind.I8 };
        var staged = new RecordingStagedArrays();
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        IJavaScriptImportResultEmitter emitter = new[]
        {
            new ByteArrayJavaScriptImportResultMarshaller(
                layouts, new FixedRuntimeImportResolver(23), new FixedStackLocalResolver(19), staged),
        }.Cast<IJavaScriptImportResultEmitter>().Single();
        var code = new EmitterTestSupport.RecordingInstructionWriter();

        emitter.Emit(CreateRequest(type, stack, consumed: 1, null, CreateInteropTarget()), code);

        Assert.Equal([CliValueKind.ManagedReference], stack);
        // Context locals: descriptor 23, result 24, handle 25, i64 temporary 27, object temporary 18.
        Assert.Equal([(type, addressLocal, 24, 19, 18)], staged.Calls);
        var instructions = code.ToInstructions();
        Assert.Equal(
            [WasmOpcodes.LocalGet, WasmOpcodes.I32Load, WasmOpcodes.LocalSet,
                WasmOpcodes.LocalGet, addressLoad, WasmOpcodes.LocalSet, WasmOpcodes.LocalGet, WasmOpcodes.Call],
            instructions.Select(instruction => instruction.Opcode));
        Assert.Equal(ByteArrayJavaScriptImportResultMarshaller.LengthOffset, (int)instructions[1].Operand.Offset);
        Assert.Equal(0u, instructions[4].Operand.Offset);
        Assert.Equal((uint)addressLocal, instructions[5].Operand.UnsignedValue);
        Assert.Equal(23u, instructions[7].Operand.UnsignedValue);
    }

    private sealed class RecordingStagedArrays : IStagedValueArrayEmitter
    {
        public List<(CliTypeIdentity, int, int, int, int)> Calls { get; } = [];

        public void Emit(IWasmInstructionWriter code, CliTypeIdentity arrayType, int addressLocal, int lengthLocal,
            int destination, int objectTemporary, OptionalFunctionIndex throwFunction) =>
            Calls.Add((arrayType, addressLocal, lengthLocal, destination, objectTemporary));
    }

    [Fact]
    public void ResolverMapsEverySupportedTypeFamilyToAStableKind()
    {
        var resolver = new JavaScriptImportResultKindResolver();
        var stringType = CliTypeIdentity.Primitive(
            "string",
            CliValueKind.ManagedReference,
            isValueType: false);
        var byteArray = CliTypeIdentity.SzArray(
            CliTypeIdentity.Primitive("u1", CliValueKind.I4));
        var hostObject = CliTypeIdentity.Named(
            new AssemblyIdentity("Tests"),
            "System.Runtime.InteropServices.JavaScript",
            "JSObject",
            isValueType: false);

        Assert.Equal(
            JavaScriptImportResultKind.String,
            ((IJavaScriptImportResultKindResolver)resolver).Resolve(stringType));
        Assert.Equal(
            JavaScriptImportResultKind.ByteArray,
            ((IJavaScriptImportResultKindResolver)resolver).Resolve(byteArray));
        Assert.Equal(
            JavaScriptImportResultKind.HostObject,
            ((IJavaScriptImportResultKindResolver)resolver).Resolve(hostObject));
        Assert.Equal(
            JavaScriptImportResultKind.Scalar,
            ((IJavaScriptImportResultKindResolver)resolver).Resolve(
                CliTypeIdentity.FromStackKind(CliValueKind.I4)));
    }

    [Fact]
    public void MarshallerDispatchesDirectlyToTheResolvedEmitter()
    {
        var selected = new RecordingEmitter();
        var registry = CreateRegistry(selected);
        var marshaller = new JavaScriptImportResultMarshaller(
            new FixedKindResolver(JavaScriptImportResultKind.String),
            registry);

        ((IJavaScriptImportResultEmitter)marshaller).Emit(
            CreateRequest(),
            new EmitterTestSupport.RecordingInstructionWriter());

        Assert.True(selected.Emitted);
    }

    [Fact]
    public void RegistryRejectsDuplicateKinds()
    {
        var registrations = Registrations(new RecordingEmitter()).ToList();
        registrations.Add(new(
            JavaScriptImportResultKind.String,
            new RecordingEmitter()));

        Assert.Throws<InvalidOperationException>(() =>
            new JavaScriptImportResultEmitterRegistry(registrations));
    }

    [Fact]
    public void RegistryRejectsMissingKinds()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new JavaScriptImportResultEmitterRegistry(
                Registrations(new RecordingEmitter())
                    .Where(registration =>
                        registration.Kind != JavaScriptImportResultKind.HostObject)));
    }

    [Fact]
    public void RegistryRejectsUnknownKinds()
    {
        var registry = CreateRegistry(new RecordingEmitter());

        Assert.Throws<InvalidOperationException>(() => registry.Get(
            (JavaScriptImportResultKind)int.MaxValue));
    }

    private static JavaScriptImportResultEmitterRegistry CreateRegistry(
        IJavaScriptImportResultEmitter selected) =>
        new JavaScriptImportResultEmitterRegistry(Registrations(selected));

    private static IEnumerable<JavaScriptImportResultEmitterRegistration> Registrations(
        IJavaScriptImportResultEmitter selected)
    {
        foreach (var kind in Enum.GetValues<JavaScriptImportResultKind>())
        {
            yield return new JavaScriptImportResultEmitterRegistration(
                kind,
                kind == JavaScriptImportResultKind.String
                    ? selected
                    : new RecordingEmitter());
        }
    }

    private static JavaScriptImportResultRequest CreateRequest(
        CliValueKind result = CliValueKind.I4,
        List<CliValueKind>? stack = null,
        int consumed = 0) => new(
        MethodSignatureModel.Create(result),
        stack ?? [],
        EmitterTestSupport.CreateMethodEmissionContext(),
        0,
        consumed,
        null,
        new InteropMarshallingTarget(new InteropImportPlan(
            [], default, default, default, default)),
        0);

    private static JavaScriptImportResultRequest CreateRequest(
        CliTypeIdentity result,
        List<CliValueKind> stack,
        int consumed,
        HostCallbackDeclaration? callback,
        InteropMarshallingTarget target) => new(
        MethodSignatureModel.Create(result),
        stack,
        EmitterTestSupport.CreateMethodEmissionContext(),
        0,
        consumed,
        callback,
        target,
        0);

    private static InteropMarshallingTarget CreateInteropTarget() => new(
        new InteropImportPlan(
            [],
            OptionalFunctionIndex.At(30),
            OptionalFunctionIndex.At(31),
            OptionalFunctionIndex.At(32),
            OptionalFunctionIndex.At(33)));

    private static HostCallbackDeclaration CreateCallback()
    {
        var method = new FakeProgram().GetMethod(EmitterTestSupport.EntryKey);
        var instance = new MethodInstanceModel(
            method,
            CliTypeIdentity.Named(
                new AssemblyIdentity("Tests"),
                "Tests",
                "Callback",
                isValueType: false),
            [],
            method.Signature);
        return new HostCallbackDeclaration(
            EmitterTestSupport.EntryKey,
            0,
            instance);
    }

    private sealed class FixedKindResolver(JavaScriptImportResultKind kind) :
        IJavaScriptImportResultKindResolver
    {
        public JavaScriptImportResultKind Resolve(CliTypeIdentity type) => kind;
    }

    private sealed class RecordingEmitter : IJavaScriptImportResultEmitter
    {
        public bool Emitted { get; private set; }

        public void Emit(
            JavaScriptImportResultRequest request,
            IWasmInstructionWriter code) => Emitted = true;
    }

    private sealed class FixedStackLocalResolver(int local) : IStackLocalResolver
    {
        public (int Slot, CliValueKind Type)? Request { get; private set; }

        public int Resolve(
            MethodEmissionContext context,
            int slot,
            CliValueKind type)
        {
            Request = (slot, type);
            return local;
        }
    }

    private sealed class FixedRuntimeImportResolver(int index) : IRuntimeImportResolver
    {
        public int Resolve(RuntimeImportSymbol symbol) => index;

        public int Resolve(RuntimeImportSymbol symbol, WasmModuleProfile profile) => index;

        public ImmutableArray<WasmFunctionImport> Resolve(WasmModuleProfile profile) => [];
    }

    private sealed class RecordingOptionalFunctionIndexValidator :
        IOptionalFunctionIndexValidator
    {
        public List<(OptionalFunctionIndex Index, string Message)> Requests { get; } = [];

        public void Validate(OptionalFunctionIndex index, string message) =>
            Requests.Add((index, message));
    }

    private sealed class RecordingJavaScriptResultHandleCapturer :
        IJavaScriptResultHandleCapturer
    {
        public int Count { get; private set; }

        public void Capture(
            IWasmInstructionWriter code,
            MethodEmissionContext context) => Count++;
    }

    private sealed class RecordingInteropHandleReleaser : IInteropHandleReleaser
    {
        public int ContextReleaseCount { get; private set; }
        public int TargetReleaseCount { get; private set; }

        public void Release(
            IWasmInstructionWriter code,
            MethodEmissionContext context,
            InteropMarshallingTarget target) => TargetReleaseCount++;

        public void Release(
            IWasmInstructionWriter code,
            MethodEmissionContext context) => ContextReleaseCount++;
    }

    private sealed class RecordingAllocationResultValidator : IAllocationResultValidator
    {
        public int Count { get; private set; }

        public void Validate(IWasmInstructionWriter code, int objectLocal, OptionalFunctionIndex throwFunction) => Count++;
    }

    private sealed class RecordingAddressInstructionEmitter : IAddressInstructionEmitter
    {
        public void Emit(IWasmInstructionWriter code, ProgramNumber address) => Emit(code, address.Value + address.Offset);

        public int Count { get; private set; }

        public void Emit(IWasmInstructionWriter code, int constant) => Count++;

        public void Emit(IWasmInstructionWriter code, AddressOperation operation) => Count++;
    }

    private sealed class RecordingJavaScriptResultLengthValidator :
        IJavaScriptResultLengthValidator
    {
        public int Count { get; private set; }

        public void Validate(
            IWasmInstructionWriter code,
            MethodEmissionContext context,
            InteropMarshallingTarget target) => Count++;
    }

    private sealed class RecordingImplicitExceptionEmitter : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Kinds.Add(kind);
    }
}
