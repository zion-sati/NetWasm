// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal sealed class CleanupCallFinder(ICalleeMethodBodyReader bodies) : ICleanupCallFinder
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public ImmutableArray<CleanupCall> Find(DirectCalls direct)
    {
        ArgumentNullException.ThrowIfNull(direct);
        var body = direct.Body;
        if (!body.ExceptionRegions.Any(static region => region.Kind == CilExceptionRegionKind.Finally)) return [];
        var code = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        var planned = Enumerable.Range(1, code.Length - 1).Where(index => direct.Offsets.Contains(code[index].Offset))
            .Select(index => (Before: code[index - 1], Call: code[index], Method: ((CilOperand.MethodInstance)code[index].Operand).Value)).ToArray();
        var guarded = planned.Where(call => HasFault(call.Method)).Select(static call => call.Call.Offset).ToArray();
        return
        [
            .. from call in planned
               where call.Before.Operation == CilOperation.LoadLocal && body.ExceptionRegions.Any(region =>
                   region.Kind == CilExceptionRegionKind.Finally && region.Handles(call.Call.Offset) &&
                   guarded.Any(region.Protects))
               select new CleanupCall(call.Call.Offset, ((CilOperand.Index)call.Before.Operand).Value, call.Method),
        ];
    }

    private bool HasFault(MethodInstanceModel method) =>
        _bodies.TryReadMethodBody(method, out var body) && body.ExceptionRegions.Any(static region => region.Kind == CilExceptionRegionKind.Fault);
}
