// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

/// <summary>What the module says of its sidecars, and every runtime type's names, which the type-symbols sidecar takes.</summary>
internal sealed record PlannedSidecars(WasmSidecarRequest Request, RuntimeTypeSymbolTable TypeSymbols);
