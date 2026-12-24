// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

internal interface IEnteredFrameAnalyzer
{
    EnteredFrame Analyze(
        StructuredMethod method,
        PublicationSites sites,
        ImmutableHashSet<StructuredExceptionGroupId> eager,
        HashSet<StructuredBlockId> loopBlocks);
}
