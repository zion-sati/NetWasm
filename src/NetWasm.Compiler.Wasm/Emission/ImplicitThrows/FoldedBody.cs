// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.ImplicitThrows;

// A body whose throws branch to one block per exception kind, and the sites of its calls in body order.
internal readonly record struct FoldedBody(byte[] Body, ImmutableArray<long> CallSites);
