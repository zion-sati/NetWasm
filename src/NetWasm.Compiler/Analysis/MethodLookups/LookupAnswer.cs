// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.MethodLookups;

// What a lookup answers on a type: the member, or none (null at run time); or that the binder would have a choice there,
// which declines the lookup.
internal readonly record struct LookupAnswer(LookupMember? Member, bool IsDeclined)
{
    public static LookupAnswer Declined => new(null, true);
}
