// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// The function types to add to a module, after its own, and the type index of each shared function.
public sealed record WasmSharedFunctionTypes(IReadOnlyList<byte[]> Added, IReadOnlyList<uint> Indices);
