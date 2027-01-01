// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.LibraryExceptions;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability;

internal sealed class LibraryReplacedExceptions(ITypeFinder types, IMethodRepository methods) : IReplacedExceptionRecorder
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public void Record(ReachabilitySession session, ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(analysis);
        var state = session.State.Exceptions;
        if (state.CanReplace) return;
        state.Throws |= analysis.Body.Body.Instructions.Any(static instruction => instruction is { Operation: CilOperation.Throw, Operand: not CilOperand.NeverRuns });
        state.CleansUp |= analysis.ReachableRegions.Any(static region => region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault);
        if (state.CanReplace) session.EnqueueGenerated(Release());
    }

    private MethodInstanceModel Release()
    {
        var type = _types.FindType(LibraryExceptionMethods.TypeName, "throw and finally");
        var method = type.Methods.Select(_methods.GetMethod).ContractMember(
            static candidate => candidate.Name == LibraryExceptionMethods.ReleaseMethodName,
            LibraryExceptionMethods.TypeName, LibraryExceptionMethods.ReleaseMethodName, "for throw and finally");
        return new(method, CliTypeIdentity.FromDefinition(type), [], method.Signature);
    }
}
