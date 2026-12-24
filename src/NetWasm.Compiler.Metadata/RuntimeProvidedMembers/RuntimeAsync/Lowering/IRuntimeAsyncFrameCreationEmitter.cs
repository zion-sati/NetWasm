// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncFrameCreationEmitter
{
    // The activation's frame, made where it has none yet.
    ImmutableArray<CilBodyElement> Emit(CilBodyLocal frame, RuntimeAsyncFrameSlots frames, MethodInstanceModel resumes);
}
