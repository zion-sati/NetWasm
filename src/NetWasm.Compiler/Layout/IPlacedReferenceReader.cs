// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal interface IPlacedReferenceReader
{
    // The reference fields of a type with explicit layout that have an address in common, by address: a store through one of
    // them is read through the others. An address only one field has is none, and a type with another layout has none.
    ImmutableArray<SharedReferenceAddress> Read(CliTypeIdentity type);
}
