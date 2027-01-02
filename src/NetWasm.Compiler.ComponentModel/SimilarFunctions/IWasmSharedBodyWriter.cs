// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmSharedBodyWriter
{
    // The shared function's body, whose callees that differ stand in the table of that index.
    byte[] Write(byte[] coreModule, WasmSharedFunction merged, IReadOnlyList<uint> functionTypes, uint table);
}
