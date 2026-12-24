// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

// The results that cross as a converted value: a date, a handle's value and a nullable.
public sealed class JavaScriptValueResultMarshallerTests
{
    private const int Descriptor = 700;
    private const int Struct = 1500;
    private const int Handle = 44;
    private const uint Convert = 61;
    private const uint Release = 62;
    private const uint ImportBase = 1000;
    private const int Destination = 90;

    private static readonly uint LeaveFrame = ImportBase + (uint)RuntimeImportSymbol.ValueFrameLeave;

    [Fact]
    public void ADateIsConvertedOnceItsDescriptorIsReleased()
    {
        var type = CliTypeIdentity.Named(new("System.Private.CoreLib"), "System", "DateTime", isValueType: true);
        var stack = new List<CliValueKind> { CliValueKind.I4, CliValueKind.I8 };
        var request = Request(type, stack, "ToDateTime");
        var calls = new List<string>();
        var run = Run(new DateJavaScriptImportResultMarshaller(new Imports(), new Destinations(CliValueKind.ValueType), new FrameAddresses()),
            request, (function, run) =>
            {
                if (function == LeaveFrame)
                {
                    calls.Add($"leave {run.PopI32()}");
                    return;
                }
                Assert.Equal(Convert, function);
                var milliseconds = BitConverter.Int64BitsToDouble(run.PopI64());
                calls.Add($"convert {milliseconds} into {run.PopI32()}");
            });

        Assert.Equal([$"leave {Descriptor}", $"convert 1234.5 into {Struct}"], calls);
        Assert.Equal(Struct, run.I32(Destination));
        Assert.Equal([CliValueKind.ValueType], stack);
    }

    [Fact]
    public void AHandlesValueIsConvertedBeforeTheHandleIsReleased()
    {
        var stack = new List<CliValueKind> { CliValueKind.I4 };
        var request = Request(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), stack, "ToObject");
        var validated = new HandleSupport();
        var calls = new List<string>();
        var run = Run(new HandleValueJavaScriptImportResultMarshaller(validated, new Capturer(), new Destinations(CliValueKind.ManagedReference)),
            request, (function, run) =>
            {
                if (function == Release)
                {
                    calls.Add($"release {run.PopI32()}");
                    return;
                }
                Assert.Equal(Convert, function);
                calls.Add($"convert {run.PopI32()}");
                run.PushI32(2222);
            });

        Assert.Equal([$"convert {Handle}", $"release {Handle}"], calls);
        Assert.Equal(2222, run.I32(Destination));
        Assert.Equal([CliValueKind.ManagedReference], stack);
        Assert.Equal((int)Release, validated.Validated.Value);
    }

    [Fact]
    public void ANullableIsWrittenBeforeItsDescriptorIsReleased()
    {
        var type = CliTypeIdentity.Named(new("System.Private.CoreLib"), "System", "Nullable", isValueType: true);
        var stack = new List<CliValueKind> { CliValueKind.I4 };
        var request = Request(type, stack, "ToNullable");
        var calls = new List<string>();
        var nullables = new RecordingNullables();
        var run = Run(new NullableJavaScriptImportResultMarshaller(new Imports(), new Destinations(CliValueKind.ValueType), new FrameAddresses(), nullables),
            request, (function, run) =>
            {
                Assert.True(function == LeaveFrame || function == RecordingNullables.Function);
                calls.Add(function == LeaveFrame ? $"leave {run.PopI32()}" : "write");
            });

        Assert.Equal(["write", $"leave {Descriptor}"], calls);
        Assert.Equal(new JavaScriptNullableFromRecord(type, new(Destination), new(request.Context.InteropDescriptor)), nullables.Move);
        Assert.Same(request.Target.Imports, nullables.Interop);
        Assert.Equal(Struct, run.I32(Destination));
        Assert.Equal([CliValueKind.ValueType], stack);
    }

    private static WasmEvaluator Run(IJavaScriptImportResultEmitter emitter, JavaScriptImportResultRequest request,
        Action<uint, WasmEvaluator> call)
    {
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        emitter.Emit(request, writer);
        var run = new WasmEvaluator(writer.ToInstructions()) { Call = call };
        run.SetAddress(request.Context.InteropDescriptor, Descriptor);
        run.Write64(Descriptor, BitConverter.DoubleToInt64Bits(1234.5));
        run.Run();
        Assert.Empty(run.Stack);
        return run;
    }

    // The call's instruction is at offset 5, where the frame keeps its result's temporary.
    private static JavaScriptImportResultRequest Request(CliTypeIdentity type, List<CliValueKind> stack, string conversion)
    {
        var context = EmitterTestSupport.CreateMethodEmissionContext();
        context = context with
        {
            ValueLayout = context.ValueLayout with { TemporaryOffsets = ImmutableDictionary<int, int>.Empty.Add(5, FrameAddresses.Offset) },
        };
        return new(MethodSignatureModel.Create(type), stack, context, 0, stack.Count, null,
            new(new InteropImportPlan([], default, default, OptionalFunctionIndex.At((int)Release), default)
            {
                Conversions = ImmutableDictionary<string, int>.Empty.Add(conversion, (int)Convert),
            }), 5);
    }

    private sealed class Destinations(CliValueKind expected) : IStackLocalResolver
    {
        public int Resolve(MethodEmissionContext context, int slot, CliValueKind type)
        {
            Assert.Equal((0, expected), (slot, type));
            return Destination;
        }
    }

    private sealed class FrameAddresses : IValueFrameAddressEmitter
    {
        public const int Offset = 24;

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int offset)
        {
            Assert.Equal(Offset, offset);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(Struct)));
        }

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, FilterCapture capture) =>
            throw new NotSupportedException();
    }

    private sealed class Imports : IRuntimeImportResolver
    {
        public int Resolve(RuntimeImportSymbol symbol) => (int)ImportBase + (int)symbol;
        public int Resolve(RuntimeImportSymbol symbol, WasmModuleProfile profile) => throw new NotSupportedException();
        public ImmutableArray<WasmFunctionImport> Resolve(WasmModuleProfile profile) => throw new NotSupportedException();
    }

    private sealed class HandleSupport : IOptionalFunctionIndexValidator
    {
        public OptionalFunctionIndex Validated { get; private set; }

        public void Validate(OptionalFunctionIndex index, string message) => Validated = index;
    }

    // Leaves the host's handle in the context's local.
    private sealed class Capturer : IJavaScriptResultHandleCapturer
    {
        public void Capture(IWasmInstructionWriter code, MethodEmissionContext context)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(Handle)));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)context.InteropHandle)));
        }
    }

    private sealed class RecordingNullables : IJavaScriptNullableEmitter
    {
        public const uint Function = 63;

        public JavaScriptNullableMove? Move { get; private set; }

        public InteropImportPlan? Interop { get; private set; }

        public void Emit(IWasmInstructionWriter code, JavaScriptNullableMove move, InteropImportPlan interop)
        {
            (Move, Interop) = (move, interop);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(Function)));
        }
    }
}
