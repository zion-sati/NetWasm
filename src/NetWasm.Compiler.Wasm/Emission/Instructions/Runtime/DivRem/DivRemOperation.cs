// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;

// One DivRem call to lower: its element type and width, and the locals its operands are in.
internal sealed record DivRemOperation(
    RuntimeIntrinsicEmissionRequest Request,
    CliTypeIdentity Element,
    int ElementSize,
    bool UsesI64,
    bool Unsigned,
    int Left,
    int Right,
    int SavedLeft)
{
    public byte DivideOpcode => (UsesI64, Unsigned) switch
    {
        (false, false) => WasmOpcodes.I32DivideSigned,
        (false, true) => WasmOpcodes.I32DivideUnsigned,
        (true, false) => WasmOpcodes.I64DivideSigned,
        (true, true) => WasmOpcodes.I64DivideUnsigned,
    };

    public byte MultiplyOpcode => UsesI64 ? WasmOpcodes.I64Multiply : WasmOpcodes.I32Multiply;

    public byte SubtractOpcode => UsesI64 ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract;
}
