// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

// The instruction offsets where every path has entered the frame, and the blocks entered at their end.
internal sealed record EnteredFrame(ImmutableHashSet<int> Offsets, HashSet<StructuredBlockId> AtEnd);
