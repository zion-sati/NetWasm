// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// The method's awaits with their locals and what their suspensions keep, the body as read for rewriting, and those locals.
internal sealed record RuntimeAsyncSitePlan(
    CilBodyDraftReading Reading,
    RuntimeAsyncSiteSplit Split,
    IReadOnlyList<CilBodyLocal> Locals);
