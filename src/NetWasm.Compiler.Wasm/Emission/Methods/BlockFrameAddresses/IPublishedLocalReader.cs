// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;

internal interface IPublishedLocalReader
{
    // The locals whose references the block's safepoints publish.
    IEnumerable<int> Read(StructuredBlockDefinition block, MethodRootMap roots);
}
