// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Outlining;

// A body with its regions replaced, and the sites of its calls in body order.
internal readonly record struct WasmOutlinedBody(byte[] Body, ImmutableArray<long> CallSites);
