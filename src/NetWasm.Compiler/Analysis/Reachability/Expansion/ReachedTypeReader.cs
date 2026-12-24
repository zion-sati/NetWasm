// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal sealed class ReachedTypeReader(ITypeIdentityResolver typeIdentities) : IReachedTypeReader
{
    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ??
        throw new ArgumentNullException(nameof(typeIdentities));

    public IEnumerable<CliTypeIdentity> Read(ReachabilitySession session) =>
        session.State.Types.Select(_typeIdentities.GetTypeIdentity).Concat(session.State.ConstructedTypes);
}
