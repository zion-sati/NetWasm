// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// A walk over an array of structs and its native copy together: how to load the array, the copy's address, and the
// locals that hold the element's index, its address in the array and its address in the copy.
internal sealed record NativeStructArrayWalk(CliTypeIdentity Element, ImmutableArray<CilBodyElement> LoadArray,
    CilBodyLocal Native)
{
    public CilBodyLocal Cursor { get; } = new(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));
    public CilBodyLocal Index { get; } = new(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
    public CilBodyLocal Managed { get; } = new(CliTypeIdentity.ManagedByReference(Element));

    public ImmutableArray<CilBodyLocal> Locals => [Cursor, Index, Managed];
}
