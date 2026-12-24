// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal sealed class SharedArrayRooter(ISharedArrayTypeOfResolver sharedArrayTypeOf) : ISharedArrayRooter
{
    private readonly ISharedArrayTypeOfResolver _sharedArrayTypeOf = sharedArrayTypeOf ??
        throw new ArgumentNullException(nameof(sharedArrayTypeOf));

    public void Root(ReachabilitySession session, IEnumerable<CliTypeIdentity> plannedAllocatedTypes)
    {
        // GetType of an object of a shared array type answers its element's array type, which CoreLib finds.
        var shared = plannedAllocatedTypes.Where(SharedArrayShapes.IsShared).ToArray();
        if (shared.Length != 0 && (session.State.SharedArrays is null || shared.Length != session.State.SharedArrays.Types.Length))
        {
            // The same CoreLib method each time the shared arrays grow.
            var typeOf = _sharedArrayTypeOf.Resolve();
            session.State.SharedArrays = new([.. shared.OrderBy(type => type.CanonicalName, StringComparer.Ordinal)], typeOf);
            session.VisitGenerated(CilOperation.Call, typeOf);
        }
    }
}
