// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// A struct held in locals is written one local per field: a list of locals that does not match the shape's fields is
// rejected before anything is written, so no field is skipped or read from the wrong local.
public sealed class StructFieldStoreEmitterTests
{
    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 7 })]
    [InlineData(new[] { 7, 8, 9 })]
    public void LocalsThatDoNotMatchTheFieldsAreRejected(int[] locals)
    {
        var shape = new StructResultShape(CliTypeIdentity.Named(new AssemblyIdentity("Stores"), "Fixture", "Pair", true),
        [
            new StructResultField(0, 4, CliTypeIdentity.Primitive("i4", CliValueKind.I4), CliValueKind.I4),
            new StructResultField(8, 8, CliTypeIdentity.Primitive("i8", CliValueKind.I8), CliValueKind.I8),
        ], 16);
        var code = new RecordingInstructionWriter();

        Assert.Throws<ArgumentException>(nameof(locals), () => StructFieldStoreEmitter.Emit(code, WasmTargetLayout.Wasm32, shape,
            locals, static _ => { }, null));

        Assert.Empty(code.ToInstructions());
    }
}
