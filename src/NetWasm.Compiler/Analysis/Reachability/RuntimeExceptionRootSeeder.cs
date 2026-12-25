// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability;

// A program that takes edits also has the exceptions they may need (OrdinaryRuntimeExceptions).
internal sealed class RuntimeExceptionRootSeeder(IReachabilityRootSeeder inner) : IReachabilityRootSeeder
{
    private readonly IReachabilityRootSeeder _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public void Seed(ReachabilitySession session, MethodDefinitionModel? entryPoint, ReachabilityRoots roots,
        IReadOnlyList<ProgramExport> exports)
    {
        ArgumentNullException.ThrowIfNull(session);
        _inner.Seed(session, entryPoint, roots, exports);
        foreach (var exception in OrdinaryRuntimeExceptions.All) session.AddImplicit(exception.Kind, exception.TypeName);
    }
}
