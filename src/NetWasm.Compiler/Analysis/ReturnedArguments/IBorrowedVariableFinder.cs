// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Slot = (bool Argument, int Index);

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal interface IBorrowedVariableFinder
{
    // The locals and arguments whose address is only ever read or written through at once, or lent to a call that it does not
    // outlive: between those, nothing but the variable's own loads and stores reaches it.
    ImmutableHashSet<Slot> Find(AddressedBody body);
}
