// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal interface IReturnedArgumentCallFinder
{
    // The calls whose reference arguments, all or some, can be passed by value and returned.
    ImmutableArray<ReturnedArgumentCall> Find(AddressedBody body);
}
