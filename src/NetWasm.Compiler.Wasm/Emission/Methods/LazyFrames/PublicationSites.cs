// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

// Where a method's safepoints publish roots: the blocks and offsets whose safepoint enters the frame on every path
// through it, and the blocks whose safepoint may enter it.
internal sealed record PublicationSites(
    HashSet<StructuredBlockId> Publishing,
    HashSet<int> PublishingOffsets,
    HashSet<StructuredBlockId> MayPublish);
