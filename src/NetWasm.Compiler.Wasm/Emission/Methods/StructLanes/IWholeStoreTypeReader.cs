// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface IWholeStoreTypeReader
{
    // The type of the storage the instruction stores a whole value into, or null when its emitter cannot write the value from its fields.
    // ownedStores: the stores another plan emits. unframedLocals: the locals that have no copy in the frame, or that a filter captures.
    CliTypeIdentity? Read(StructuredMethod method, CilInstruction store, IReadOnlySet<int> ownedStores, IReadOnlySet<int> unframedLocals);
}
