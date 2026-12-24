// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Outlining;

internal static class WasmOutlineLocalKinds
{
    // The kind a local passes between functions as, or none for a local that cannot: the region analyzer fails a region
    // that would pass one.
    public static CliValueKind? Of(WasmValueType type) => type switch
    {
        WasmValueType.I32 => CliValueKind.I4,
        WasmValueType.I64 => CliValueKind.I8,
        WasmValueType.F32 => CliValueKind.F4,
        WasmValueType.F64 => CliValueKind.F8,
        WasmValueType.V128 => CliValueKind.V128,
        _ => null,
    };
}
