// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.ObjectAllocation;

public sealed class ObjectAllocationCallEmitterTests
{
    private static readonly RuntimeImportSelection Selection =
        new(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeFinalization: true);

    // Only the runtime function that is inlined is told whether the object has references.
    [Theory]
    [InlineData(false, false, "Allocate", new[] { 7 })]
    [InlineData(false, true, "Allocate", new[] { 7 })]
    [InlineData(true, false, "AllocateObject", new[] { 7, 0 })]
    [InlineData(true, true, "AllocateObject", new[] { 7, 1 })]
    public void TheSizeTheTypeAndTheReferencesArePushed(bool inline, bool references, string function, int[] constants)
    {
        var runtime = new Runtime();
        var code = new RecordingInstructionWriter();

        new ObjectAllocationCallEmitter(new AddressInstructionEmitter(new RecordingLayoutProvider(WasmTargetLayout.Wasm64)), runtime).Emit(
            code, new(Selection, inline), Layout(references));

        var written = code.ToInstructions();
        Assert.Equal(24, written[0].Operand.Signed64Value);
        Assert.Equal(constants, written.Skip(1).Select(static item => (int)item.Operand.SignedValue));
        Assert.Equal([(function, Selection, written.Length)], runtime.Calls);
    }

    [Fact]
    public void NeedsCode()
    {
        var emitter = new ObjectAllocationCallEmitter(new AddressInstructionEmitter(new RecordingLayoutProvider()), new Runtime());
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, default, Layout(false)));
    }

    private static ObjectLayout Layout(bool references) =>
        new RecordingLayoutProvider { ObjectReferenceOffsets = references ? [8] : [] }.GetObjectLayout(TypeKey) with { Size = 24, TypeId = Numbers.Type(7) };

    // Records each call, after how many instructions, and writes nothing.
    private sealed class Runtime : IRuntimeImportCallEmitter
    {
        public List<(string, RuntimeImportSelection, int)> Calls { get; } = [];

        public void Emit(IWasmInstructionWriter code, RuntimeImportSymbol symbol, RuntimeImportSelection selection) =>
            Calls.Add((symbol.ToString(), selection, ((RecordingInstructionWriter)code).ToInstructions().Length));
    }
}
