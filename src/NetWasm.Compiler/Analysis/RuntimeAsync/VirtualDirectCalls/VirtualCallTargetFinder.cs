// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;

internal sealed class VirtualCallTargetFinder(IDelegateTypeRecognizer delegates, IDeclinableMethodProver declinable) :
    IVirtualCallTargetFinder
{
    private readonly IDelegateTypeRecognizer _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly IDeclinableMethodProver _declinable = declinable ?? throw new ArgumentNullException(nameof(declinable));

    public IEnumerable<MethodInstanceModel>? Find(ReachableProgram program, ManagedMethodBody caller, CilInstruction call)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(call);
        if (call is not
            {
                Operation: CilOperation.Call or CilOperation.CallVirtual,
                Operand: CilOperand.MethodInstance { Value: var method },
            } ||
            _delegates.Recognize(method.DeclaringType) || !_declinable.Prove(method))
        {
            return null;
        }
        if (program.DispatchCallSites.TryGetValue($"{caller.Method.CanonicalName}@{call.Offset:x8}", out var site))
            return site.Targets.Select(target => target.Method);
        return [method];
    }
}
