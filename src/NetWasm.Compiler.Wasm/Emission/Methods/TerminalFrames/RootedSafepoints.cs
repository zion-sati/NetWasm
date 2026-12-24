// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

// The safepoints that hold roots, the block of each offset, and the blocks those safepoints are in.
internal sealed record RootedSafepoints(IReadOnlyList<SafepointRootMap> Points,
    IReadOnlyDictionary<int, StructuredBlockId> BlockOf, IReadOnlySet<StructuredBlockId> Blocks);
