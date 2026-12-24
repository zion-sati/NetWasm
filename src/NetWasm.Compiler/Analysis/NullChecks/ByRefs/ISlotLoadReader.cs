// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface ISlotLoadReader
{
    // Where the value a load of the local or argument pushes comes from; its kind on the stack, null where unknown.
    AddressOrigin Read((bool IsArgument, int Index) slot, CliValueKind? pushed, ByRefBlockState state, ByRefMethodFacts facts);
}
