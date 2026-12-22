// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// How many instructions name a local, and the block that has them all, or null when several blocks have one.
internal readonly record struct LocalReferences(int Count, StructuredBlockId? Block);
