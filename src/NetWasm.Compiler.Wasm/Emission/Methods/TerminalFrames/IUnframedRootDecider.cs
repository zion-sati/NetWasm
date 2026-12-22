// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal interface IUnframedRootDecider
{
    // Whether the safepoints of the blocks that run without the value frame hold no root the frame would store.
    bool Decide(TerminalFrameFacts facts, IReadOnlySet<StructuredBlockId> unframed);
}
