// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// One await that may suspend, and what its code works with. Outlined: its suspension path is marked to move out of the
// method. SuspensionReturn: how its suspension returns.
internal sealed record RuntimeAsyncAwaitRequest(
    RuntimeAsyncSite Site,
    RuntimeAsyncMethod Method,
    RuntimeAsyncFrameSlots Frames,
    CilBodyLocal Frame,
    RuntimeAsyncLocals Locals,
    bool Outlined,
    IReadOnlyList<CilBodyElement> SuspensionReturn,
    int? Source);
