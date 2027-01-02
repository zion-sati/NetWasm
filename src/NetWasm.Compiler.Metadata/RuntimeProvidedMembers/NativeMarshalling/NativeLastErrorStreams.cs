// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// What runs right before a native call's arguments load and right after the call returns, its result still on the stack.
internal sealed record NativeLastErrorStreams(ImmutableArray<CilBodyElement> Clear, ImmutableArray<CilBodyElement> Save)
{
    internal static readonly NativeLastErrorStreams None = new([], []);
}
