// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeStructStringFreer
{
    // Frees the strings the native copy in the buffer points to, whoever put them there. Empty for a struct without one.
    ImmutableArray<CilBodyElement> Free(CilBodyLocal buffer);
}
