// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// What the lowered body is composed from.
internal sealed record RuntimeAsyncRewriteRequest(
    CilMethodBody Body,
    CilBodyDraftReading Reading,
    RuntimeAsyncMethod Method,
    RuntimeAsyncLocals Locals,
    RuntimeAsyncExits Exits,
    RuntimeAsyncSiteSplit Split,
    IReadOnlyDictionary<int, RuntimeAsyncSite> SiteAt,
    RuntimeAsyncFrameSlots? Frames,
    CilBodyLocal? Frame,
    RuntimeAsyncCallOffsets Calls,
    RuntimeAsyncDispatchPlan Dispatch);
