// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

// What one method's placement is decided from: its top-level regions with their blocks, the blocks that need the
// value frame and the safepoints that hold roots.
internal sealed record TerminalFrameFacts(StructuredMethod Method, ValueFrameLayout Layout, MethodRootMap Roots,
    ImmutableArray<IReadOnlySet<StructuredBlockId>> RegionBlocks, IReadOnlySet<StructuredBlockId> Required,
    RootedSafepoints Rooted, bool CopyTails);
