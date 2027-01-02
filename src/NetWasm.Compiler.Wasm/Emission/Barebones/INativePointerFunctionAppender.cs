// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal interface INativePointerFunctionAppender
{
    void Append(IList<WasmFunctionDefinition> functions, NativeCallbackPlan callbacks, ImmutableArray<NativeCallTrampoline> trampolines);
}
