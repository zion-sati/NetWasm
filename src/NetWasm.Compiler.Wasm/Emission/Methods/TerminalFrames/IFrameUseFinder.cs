// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal interface IFrameUseFinder
{
    // The blocks that need the value frame, or null when the blocks do not show every use of it.
    IReadOnlySet<StructuredBlockId>? Find(StructuredMethod method, ValueFrameLayout layout, IReadOnlySet<StructuredBlockId> blocks);
}
