// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

internal sealed class MethodProgramBuilder : IMethodProgramBuilder
{
    public ReachableProgram Build(ManagedMethodBody method, AnalyzedSites sites, IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(allocatedTypes);
        return new(null,
            ProgramCollections.Adopt(new Dictionary<EntityKey, ManagedMethodBody> { [method.Method.Definition.Key] = method }),
            ProgramCollections.EmptySet<EntityKey>(), ProgramCollections.EmptySet<EntityKey>(), [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
        {
            AllocatedTypes = [.. allocatedTypes],
            DispatchCallSites = sites.DispatchCallSites.ToProgramDictionary(StringComparer.Ordinal),
            TypeTestSites = sites.TypeTestSites,
        };
    }
}
