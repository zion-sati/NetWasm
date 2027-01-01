// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ExceptionAndReturnEmitterTests
{
    [Fact]
    public void ThrowChecksNullAndCallsTheSharedThrowFunction()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var emitter = CreateEmitter(imports);
        var request = CreateRequest(
            CilOperation.Throw,
            [CliValueKind.ManagedReference]);

        Emit(emitter, request);

        // The null check and the throw itself both call the shared function, which begins
        // dispatch, so the method holds no throw instruction.
        var code = GetCodeBytes(request);
        Assert.Empty(request.Stack);
        Assert.Equal(
            [WasmOpcodes.Call, ManagedThrowFunction, WasmOpcodes.Unreachable],
            code[^3..]);
        Assert.True(ContainsManagedThrow(code[..^3]));
        ReadOnlySpan<byte> beginThrow =
            [WasmOpcodes.Call, checked((byte)imports.Resolve(RuntimeImportSymbol.BeginThrow))];
        Assert.True(code.AsSpan().IndexOf(beginThrow) < 0);
    }

    [Fact]
    public void EndFilterRequiresFilterContextAndSingleValue()
    {
        var invalid = CreateRequest(CilOperation.EndFilter, [CliValueKind.I4]);
        var validRequest = CreateRequest(CilOperation.EndFilter, [CliValueKind.I4]);
        var validCode = GetCodeWriter(validRequest);
        var valid = validRequest with
        {
            Context = CreateMethodEmissionContext(2) with { IsFilterFunclet = true },
        };
        var emitter = CreateEmitter();

        Assert.Throws<InvalidOperationException>(() =>
            Emit(emitter, invalid));
        Emit(emitter, valid, validCode);

        Assert.Empty(valid.Stack);
        Assert.Contains(WasmOpcodes.Return, GetCodeBytes(validRequest));
    }

    [Fact]
    public void ReturnLeavesFramesAndReturnsScalar()
    {
        var request = CreateRequest(CilOperation.Return, [CliValueKind.I4]);

        Emit(CreateEmitter(), request);

        Assert.Empty(request.Stack);
        Assert.Contains(WasmOpcodes.Return, GetCodeBytes(request));
    }

    [Fact]
    public void OnlyASuspensionReturnLeavesTheProtectedBlocksAroundItInnermostFirst()
    {
        var program = new FakeProgram();
        var method = Structure(program, program.GetMethod(EntryKey),
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return));
        var outer = new StructuredExceptionGroup(new(0), null, 0, 1, [], [], [], null, null);
        var inner = new StructuredExceptionGroup(new(1), outer.Id, 0, 1, [], [], [], null, null);
        var outside = CreateMethodEmissionContext(2);
        var context = outside with
        {
            ProtectedBlocks = outside.ProtectedBlocks
                .Push(new ExceptionFrameRequest(method, outer, outside, null))
                .Push(new ExceptionFrameRequest(method, inner, outside, null)),
        };
        var frames = new RecordingExceptionFrameSteps();
        var emitter = CreateEmitter(frames: frames);
        var suspension = CreateInstructionRequest(CilOperation.Return, [CliValueKind.I4], context: context, maxStack: 2);
        suspension = suspension with { Instruction = suspension.Instruction with { Suspends = true } };
        RegisterInstructionWriter(suspension, new EmitterTestSupport.RecordingInstructionWriter());

        Emit(emitter, CreateInstructionRequest(CilOperation.Return, [CliValueKind.I4], context: context, maxStack: 2));
        Assert.Empty(frames.Steps);
        Emit(emitter, suspension);

        Assert.Equal([(ExceptionFrameStep.Leave, inner.Id), (ExceptionFrameStep.Leave, outer.Id)], frames.Steps);
        Assert.Contains(WasmOpcodes.Return, GetCodeBytes(suspension));
    }

    [Theory]
    [InlineData(CliValueKind.ManagedAddress, CliValueKind.NativeInt)]
    [InlineData(CliValueKind.NativeInt, CliValueKind.ManagedAddress)]
    public void Memory64ReturnReadsTheActualCompatibleAddressLocal(
        CliValueKind declared,
        CliValueKind actual)
    {
        var program = new FakeProgram();
        var definition = program.GetMethod(EntryKey) with
        {
            Signature = MethodSignatureModel.Create(declared),
        };
        var context = CreateMethodEmissionContext();
        var request = WithBody(
            CreateInstructionRequest(
                CilOperation.Return,
                [actual],
                context: context),
            new CilMethodBody(definition, 2, [], []));

        Emit(CreateEmitter(target: WasmTargetLayout.Wasm64), request);

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        var actualLocal = WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            context.StackLocals,
            0,
            actual,
            WasmTargetLayout.Wasm64);
        Assert.Contains(instructions, instruction =>
            instruction.Opcode == WasmOpcodes.LocalGet &&
            instruction.Operand.UnsignedValue == (uint)actualLocal);
    }

    [Fact]
    public void RethrowLeavesTheMethodFramesToItsCatcherAndClearsStack()
    {
        var request = CreateRequest(CilOperation.Rethrow, [CliValueKind.I4]);
        var actual = request with
        {
            Context = request.Context with { ActiveCatchCellFrame = 9 },
        };
        RegisterInstructionWriter(actual,
            new EmitterTestSupport.RecordingInstructionWriter());

        Emit(CreateEmitter(), actual);

        Assert.Empty(actual.Stack);
        Assert.Contains(WasmOpcodes.Throw, GetCodeBytes(actual));
    }

    [Fact]
    public void EndFinallyOwnsCommandAndWritesNothing()
    {
        var request = CreateRequest(CilOperation.EndFinally, []);

        Emit(CreateEmitter(), request);

        Assert.Empty(GetCodeBytes(request));
    }

    [Fact]
    public void RethrowRejectsMissingLexicalCatchBeforeWritingInstructions()
    {
        var request = CreateRequest(CilOperation.Rethrow, []);
        Assert.Throws<InvalidOperationException>(() => Emit(CreateEmitter(), request));
        Assert.Empty(GetCodeBytes(request));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void RethrowReloadsTheLexicalCatchRootBeforeDispatch(WasmTarget target)
    {
        var layout = WasmTargetLayout.For(target);
        var request = CreateRequest(CilOperation.Rethrow, []);
        var actual = request with { Context = request.Context with { ActiveCatchCellFrame = 9 } };
        var code = new RecordingInstructionWriter();
        RegisterInstructionWriter(actual, code);
        Emit(CreateEmitter(target: layout), actual);
        var instructions = code.ToInstructions();
        Assert.Equal(WasmOpcodes.LocalGet, instructions[0].Opcode);
        // The catch's cell frame holds the exception in its one slot.
        Assert.Equal(9u, instructions[0].Operand.UnsignedValue);
        Assert.Equal(target == WasmTarget.Wasm64 ? WasmOpcodes.I64Load : WasmOpcodes.I32Load,
            instructions[1].Opcode);
        Assert.Equal(0u, instructions[1].Operand.Offset);
        Assert.Equal(WasmOpcodes.LocalSet, instructions[2].Opcode);
        Assert.Equal((uint)actual.Context.ExceptionTemporary, instructions[2].Operand.UnsignedValue);
    }

    [Fact]
    public void EndFinallyRejectsMissingRequest()
    {
        var command = CreateEmitter().Commands.Single(item =>
            item.Operation == CilOperation.EndFinally);

        Assert.Throws<ArgumentNullException>(() => command.Emit(
            null!,
            new EmitterTestSupport.RecordingInstructionWriter(),
            CreateFunctionIndexResolver()));
    }

    [Fact]
    public void EndFilterRejectsWrongStackDepthInsideFilter()
    {
        var request = CreateRequest(CilOperation.EndFilter, []) with
        {
            Context = CreateMethodEmissionContext(2) with { IsFilterFunclet = true },
        };
        RegisterInstructionWriter(request,
            new EmitterTestSupport.RecordingInstructionWriter());

        Assert.Throws<InvalidOperationException>(() => Emit(CreateEmitter(), request));
    }

    [Fact]
    public void ReturnCopiesValueTypeAndSupportsVoidAndMethodInstanceSignatures()
    {
        var program = new FakeProgram();
        var definition = program.GetMethod(EntryKey);
        var valueType = CliTypeIdentity.Named(Assembly, "Test", "Value",
            isValueType: true, CliValueKind.ValueType);
        var valueRequest = WithBody(CreateRequest(CilOperation.Return,
            [CliValueKind.ValueType]), new CilMethodBody(definition with
            {
                Signature = MethodSignatureModel.Create(valueType),
            }, 2, [], []));
        var voidRequest = WithBody(CreateRequest(CilOperation.Return, []),
            new CilMethodBody(definition with
            {
                Signature = MethodSignatureModel.Create(CliValueKind.Void),
            }, 2, [], []));
        var instance = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(Assembly, "Test", "Generic", isValueType: false),
            [], MethodSignatureModel.Create(CliValueKind.I8));
        var instanceRequest = WithBody(CreateRequest(CilOperation.Return,
            [CliValueKind.I8]), new CilMethodBody(definition, 2, [], [])
            {
                MethodInstance = instance,
            });

        Emit(CreateEmitter(), valueRequest);
        Emit(CreateEmitter(), voidRequest);
        Emit(CreateEmitter(), instanceRequest);

        Assert.Contains(WasmOpcodes.Prefixed, GetCodeBytes(valueRequest));
        Assert.DoesNotContain(WasmOpcodes.I32Load, GetCodeBytes(valueRequest));
        Assert.DoesNotContain(WasmOpcodes.I32Store, GetCodeBytes(valueRequest));
        Assert.Contains(WasmOpcodes.Return, GetCodeBytes(voidRequest));
        Assert.Contains(WasmOpcodes.Return, GetCodeBytes(instanceRequest));
    }

    [Fact]
    public void ExposesEachExceptionAndReturnCommandOnce()
    {
        Assert.Equal(
            [CilOperation.Throw, CilOperation.Rethrow, CilOperation.EndFilter,
                CilOperation.EndFinally, CilOperation.Return],
            CreateEmitter().Commands.Select(command => command.Operation));
    }

    [Fact]
    public void AThrowNeedsItsParts()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);
        var (exceptions, roots, addresses) = (new ImplicitExceptionEmitter(layouts), CreateFilterEnvironmentRoots(layouts), CreateAddressInstructions(layouts));
        Assert.Throws<ArgumentNullException>("exceptions", () => new RuntimeThrowEmitter(null!, roots, addresses));
        Assert.Throws<ArgumentNullException>("filterEnvironmentRoots", () => new RuntimeThrowEmitter(exceptions, null!, addresses));
        Assert.Throws<ArgumentNullException>("addresses", () => new RuntimeThrowEmitter(exceptions, roots, null!));
    }

    private static IInstructionCommandProvider CreateEmitter(
        RuntimeImportCatalog? imports = null,
        WasmTargetLayout? target = null,
        IExceptionFrameStepEmitter? frames = null)
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider(target ?? WasmTargetLayout.Wasm32);
        var actualImports = imports ?? WasmRuntimeImports.CreateCatalog();
        var types = CreateArgumentSignatureTypes(program);
        var exceptions = new ImplicitExceptionEmitter(layouts);
        var addresses = CreateAddressInstructions(layouts);
        return new[]
        {
            new ExceptionAndReturnEmitter(layouts, actualImports,
                new RuntimeThrowEmitter(exceptions, CreateFilterEnvironmentRoots(layouts), addresses), CreateMethodFrameExit(actualImports),
                new NetWasm.Compiler.Wasm.Emission.StructResults.ValueTypeReturnConventionFactory(new NetWasm.Compiler.Wasm.Emission.StructResults.NullStructResultClassifier(), new NetWasm.Compiler.Wasm.Emission.StructResults.StructResultEmitter(layouts), layouts, new SmallValueCopyEmitter(new BulkValueCopyEmitter(layouts))),
                frames ?? new RecordingExceptionFrameSteps()),
        }.Cast<IInstructionCommandProvider>().Single();
    }

    private static InstructionEmissionRequest CreateRequest(
        CilOperation operation,
        IEnumerable<CliValueKind> stack) =>
        CreateInstructionRequest(operation, stack, maxStack: 2);

    private static InstructionEmissionRequest WithBody(
        InstructionEmissionRequest request,
        CilMethodBody body)
    {
        var actual = request with { Header = Header(body) };
        RegisterInstructionWriter(actual,
            new EmitterTestSupport.RecordingInstructionWriter());
        return actual;
    }

    // Records each frame step a return writes, by its block.
    private sealed class RecordingExceptionFrameSteps : IExceptionFrameStepEmitter
    {
        public List<(ExceptionFrameStep Step, StructuredExceptionGroupId Group)> Steps { get; } = [];

        public void Emit(IWasmInstructionWriter code, ExceptionFrameStep step, StructuredMethod method,
            StructuredExceptionGroup group, MethodEmissionContext context,
            IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> exceptionMetadata) =>
            Steps.Add((step, group.Id));
    }

    private static void Emit(IInstructionCommandProvider provider,
        InstructionEmissionRequest request,
        IWasmInstructionWriter? writer = null)
    {
        var command = provider.Commands.Single(item =>
            item.Operation == request.Instruction.Operation);
        command.Emit(request, writer ?? GetCodeWriter(request),
            CreateFunctionIndexResolver());
    }
}
