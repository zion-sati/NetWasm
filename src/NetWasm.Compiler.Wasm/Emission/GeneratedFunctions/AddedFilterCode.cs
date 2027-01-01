// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

/// <summary>The functions of filters that an edit adds, and the one through which the runtime calls all filters.</summary>
internal sealed record AddedFilterCode(ImmutableArray<WasmFunctionDefinition> Functions, WasmFunctionDefinition Dispatcher);
