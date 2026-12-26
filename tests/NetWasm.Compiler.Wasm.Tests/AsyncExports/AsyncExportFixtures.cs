// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.AsyncExports;

// An export of the test program's entry method, a frame for it, and its code in words, where the runtime's functions go by
// their names.
internal static class AsyncExportFixtures
{
    public const int TaskLocal = 10;
    public const uint Method = 30;
    public const uint ArgumentFactory = 31;
    public const uint AsTask = 32;

    private const uint FirstRuntimeFunction = 10_000;

    public static readonly CliTypeIdentity Number = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity Date = CliTypeIdentity.Named(Assembly, "System", "DateTime", isValueType: true);
    public static readonly CliTypeIdentity ReturnedTask = CliTypeIdentity.Named(Assembly, "Test", "Task", isValueType: false);
    public static readonly CliTypeIdentity ReturnedValueTask = CliTypeIdentity.Named(Assembly, "Test", "ValueTask", isValueType: true);

    public static readonly InteropImportPlan Interop = new([], default, default, default, default)
    {
        Conversions = ImmutableDictionary<string, int>.Empty.Add(JavaScriptConversion.ToManaged(Date)!, 77),
    };

    public static AsyncExport Export(
        bool valueTask = false, bool factory = false, bool javaScript = true, params CliTypeIdentity[] parameters)
    {
        var definition = new FakeProgram().GetMethod(EntryKey) with
        {
            Signature = MethodSignatureModel.Create(valueTask ? ReturnedValueTask : ReturnedTask, parameters),
        };
        MethodInstanceModel Instance(EntityKey key) => new(definition with { Key = key }, ReturnedTask, [], definition.Signature);
        return new(definition,
            new JavaScriptAsyncMethodBinding(EntryKey, new(valueTask ? JavaScriptAsyncReturnKind.ValueTask : JavaScriptAsyncReturnKind.Task, Number),
                ReturnedTask, Instance(EntryKey), Instance(EntryKey), Instance(EntryKey))
            { ValueTaskAsTask = Instance(StringMethodKey) },
            new RuntimeImportSelection(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeFinalization: true),
            factory ? ConstructorKey : null, javaScript ? Interop : null);
    }

    public static AsyncExportFrame Frame(IReadOnlyDictionary<int, AsyncExportReference>? references = null, JavaScriptValueFrame? converted = null,
        ImmutableArray<CliValueKind>? resultFields = null, params int[] parameterLocals) =>
        new([.. parameterLocals, TaskLocal], TaskLocal, (references ?? ImmutableDictionary<int, AsyncExportReference>.Empty).ToImmutableSortedDictionary(),
            converted, resultFields ?? [], [.. Enumerable.Repeat(CliValueKind.I4, 12)]);

    public static IFunctionIndexResolver Functions() => CreateFunctionIndexResolver(indices: new FunctionIndexMap(
        ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty
            .Add(EntryKey, new((int)Method)).Add(ConstructorKey, new((int)ArgumentFactory)).Add(StringMethodKey, new((int)AsTask)), [], [], [])
    {
        ManagedThrowFunctionIndex = OptionalFunctionIndex.At(7),
    });

    public static string[] Words(RecordingInstructionWriter code) => [.. code.ToInstructions().Select(static item =>
        item.Opcode == WasmOpcodes.LocalGet ? $"get {item.Operand.UnsignedValue}"
        : item.Opcode == WasmOpcodes.LocalSet ? $"set {item.Operand.UnsignedValue}"
        : item.Opcode == WasmOpcodes.LocalTee ? $"tee {item.Operand.UnsignedValue}"
        : item.Opcode == WasmOpcodes.Branch ? $"br {item.Operand.UnsignedValue}"
        : item.Opcode == WasmOpcodes.Throw ? $"throw {item.Operand.UnsignedValue}"
        : item.Opcode == WasmOpcodes.TryTable ? item.Operand.ByteValue == 0 ? $"try {item.Operand.TagIndex}" : "try all"
        : item.Opcode == WasmOpcodes.I32Constant ? $"i32 {item.Operand.SignedValue}"
        : item.Opcode == WasmOpcodes.I64Constant ? $"i64 {item.Operand.Signed64Value}"
        : item.Opcode == WasmOpcodes.Call && item.Operand.UnsignedValue >= FirstRuntimeFunction
            ? $"{(RuntimeImportSymbol)(item.Operand.UnsignedValue - FirstRuntimeFunction)}"
        : item.Opcode == WasmOpcodes.Call ? $"call {item.Operand.UnsignedValue}"
        : item.Operand.Shape == WasmInstructionOperandShape.MemoryArgument ? $"{Name(item.Opcode)} +{item.Operand.Offset}"
        : Name(item.Opcode))];

    private static string Name(byte opcode) =>
        opcode == WasmOpcodes.Block ? "block"
        : opcode == WasmOpcodes.End ? "end"
        : opcode == WasmOpcodes.If ? "if"
        : opcode == WasmOpcodes.Else ? "else"
        : opcode == WasmOpcodes.I32EqualZero ? "i32.eqz"
        : opcode == WasmOpcodes.I64EqualZero ? "i64.eqz"
        : opcode == WasmOpcodes.I32Add ? "i32.add"
        : opcode == WasmOpcodes.I64Add ? "i64.add"
        : opcode == WasmOpcodes.I32Load ? "i32.load"
        : opcode == WasmOpcodes.I64Load ? "i64.load"
        : opcode == WasmOpcodes.I32Store ? "i32.store"
        : opcode == WasmOpcodes.I64Store ? "i64.store"
        : $"op {opcode}";

    // Calls each runtime function at an index Words names it by, with the export's own selection of them.
    public sealed class Runtime(RuntimeImportSelection expected) : IRuntimeImportCallEmitter
    {
        public void Emit(IWasmInstructionWriter code, RuntimeImportSymbol symbol, RuntimeImportSelection selection)
        {
            Assert.Equal(expected, selection);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(FirstRuntimeFunction + (uint)symbol)));
        }
    }

    // Marks each step of the value frame: 1 where it is entered, 2 where a slot's address is pushed, 3 where it is left.
    public sealed class ValueFrameSteps : IJavaScriptValueFrameEmitter
    {
        public List<JavaScriptValueFrameStep> Steps { get; } = [];

        public void Emit(IWasmInstructionWriter code, JavaScriptValueFrameStep step)
        {
            Steps.Add(step);
            Mark(code, step switch { JavaScriptValueFrameEnter => 1, JavaScriptValueFrameAddress => 2, _ => 3 });
        }
    }

    public static void Mark(IWasmInstructionWriter code, int mark) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(mark)));
}
