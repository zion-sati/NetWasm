// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// Counts each local's loads, stores and address loads, by the local's index; a local never named has no entry.
internal interface ILocalReferenceReader
{
    IReadOnlyDictionary<int, LocalReferences> Read(StructuredMethod method);
}
