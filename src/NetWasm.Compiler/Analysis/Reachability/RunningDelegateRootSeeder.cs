// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability;

// A program that takes a running one's place has the methods that one's delegates may call, as if it made such delegates.
internal sealed class RunningDelegateRootSeeder(IReachabilityRootSeeder inner, IDelegateMethodClassifier delegateMethods) : IReachabilityRootSeeder
{
    private readonly IReachabilityRootSeeder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));

    public void Seed(ReachabilitySession session, MethodDefinitionModel? entryPoint, ReachabilityRoots roots,
        IReadOnlyList<ProgramExport> exports)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(roots);
        _inner.Seed(session, entryPoint, roots, exports);
        foreach (var method in roots.CallableMethods)
        {
            // Another delegate's Invoke is the runtime's (ReachabilityInstructionAnalyzer).
            if (_delegateMethods.Classify(method) == DelegateMethodKind.Invoke) session.State.Types.Add(method.Definition.DeclaringType);
            else session.VisitMethod(CilOperation.Call, method);
            session.AddCallable(method);
        }
    }
}
