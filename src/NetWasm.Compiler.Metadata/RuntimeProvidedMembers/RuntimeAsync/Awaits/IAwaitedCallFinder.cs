// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// Finds the call at an index an await of a type can take at once, by its offset, or null.
internal interface IAwaitedCallFinder
{
    int? Find(ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity awaited);
}
