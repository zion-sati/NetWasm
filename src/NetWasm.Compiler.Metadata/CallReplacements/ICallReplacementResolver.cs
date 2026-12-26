// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.CallReplacements;

public interface ICallReplacementResolver
{
    // The method each site calls instead, once every replacement is known to fit the program; fails on the first that
    // does not, and on two for one site.
    ImmutableDictionary<CallReplacementSite, EntityKey> Resolve(ImmutableArray<CallReplacement> replacements);
}
