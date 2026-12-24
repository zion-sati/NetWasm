// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// How a block builds a temporary field by field: the pushes of its address, each field store with its lane, and its
// clear, all by offset.
internal sealed record TemporaryLanes(ImmutableArray<int> Addresses, ImmutableArray<(int Store, int Lane)> Stores, int Clear);
