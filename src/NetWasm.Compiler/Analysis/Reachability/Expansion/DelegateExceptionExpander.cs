// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal sealed class DelegateExceptionExpander(IDelegateTypeRecognizer delegateTypes) : IDelegateExceptionExpander
{
    private readonly IDelegateTypeRecognizer _delegateTypes = delegateTypes ??
        throw new ArgumentNullException(nameof(delegateTypes));

    public void Expand(ReachabilitySession session)
    {
        if (session.State.AllocatedTypes.Any(_delegateTypes.Recognize))
        {
            session.AddImplicit(ManagedExceptionKind.Argument, "System.ArgumentException");
            session.AddImplicit(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException");
        }
    }
}
