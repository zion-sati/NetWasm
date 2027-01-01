// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.UnusedImports;

// A module's imports, none of which names a function of a runtime feature the module does not use, and the features of
// that kind it does use, in ordinal order.
internal sealed record UsedRuntimeImports(ImmutableArray<WasmFunctionImport> Imports, ImmutableArray<string> Features);
