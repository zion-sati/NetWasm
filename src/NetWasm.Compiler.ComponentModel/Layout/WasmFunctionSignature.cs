// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// A function type's parameter and result value types, one byte each, as a module without typed references has them.
internal sealed record WasmFunctionSignature(WasmValueType[] Parameters, WasmValueType[] Results);
