// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal interface IOverwrittenVariableAddressFinder
{
    // The instructions that load the address of a local or argument which may be written before the address is used: a value
    // loaded in the address's place would be the one from before that write.
    ImmutableHashSet<int> Find(AddressedBody body);
}
