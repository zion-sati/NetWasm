// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal interface IRootedSafepointFinder
{
    // The safepoints that hold roots by their blocks, or null when one is outside every block.
    RootedSafepoints? Find(StructuredMethod method, MethodRootMap roots, IReadOnlySet<StructuredBlockId> blocks);
}
