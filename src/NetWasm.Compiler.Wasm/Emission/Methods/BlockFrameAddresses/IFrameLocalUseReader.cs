// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;

internal interface IFrameLocalUseReader
{
    // The locals whose frame address the instruction's code reads.
    IEnumerable<int> Read(CilInstruction instruction, ValueFrameLayout layout);
}
