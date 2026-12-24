// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncCallOffsetFinder
{
    // The offsets of the body's instructions its awaits change.
    RuntimeAsyncCallOffsets Find(CilMethodBody body, RuntimeAsyncSiteSplit split);
}
