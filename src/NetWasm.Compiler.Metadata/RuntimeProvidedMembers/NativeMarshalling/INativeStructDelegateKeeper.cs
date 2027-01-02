// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeStructDelegateKeeper
{
    // Keeps the delegates in the managed struct at the address the elements push alive until here: native code may still call the
    // pointers its copy holds. Empty for a struct without one.
    ImmutableArray<CilBodyElement> KeepAlive(ImmutableArray<CilBodyElement> managed);
}
