// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Analysis.Constants.NonNullBlocks;

internal interface INonNullNeedsResolver
{
    // What a call's result needs to be a reference that is not null: the methods it can come from, or null where it is
    // no reference, they are not known, or they are more than are followed.
    ImmutableHashSet<string>? Resolve(MethodInstanceModel caller, ImmutableArray<CilInstruction> block, int position,
        MethodInstanceModel target, IReadOnlyDictionary<string, DispatchCallSiteModel> sites);

    // What a field's value needs: the field alone.
    ImmutableHashSet<string> Resolve(EntityKey field);
}
