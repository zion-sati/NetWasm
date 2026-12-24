// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmFunctionSignatureReader
{
    // The parameter and result value types of each function type of the module, in order.
    WasmFunctionSignature[] Read(byte[] coreModule, IReadOnlyList<WasmMergeRange> types);
}
