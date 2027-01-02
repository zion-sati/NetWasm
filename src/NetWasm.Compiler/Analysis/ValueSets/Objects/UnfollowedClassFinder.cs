// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Objects;

// An object of any class may exist. Code that is cut may lead only where a later reduction cannot, and one that reads a field
// nothing stores as its default does not ask whether an object has it.
internal sealed class UnfollowedClassFinder : IConstructedClassFinder
{
    private static readonly IMembership<EntityKey> None = Lookups.Of(new HashSet<EntityKey>());

    public IMembership<EntityKey> Find(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return None;
    }
}
