// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

internal sealed class TerminalCallSiteChecker : ITerminalCallSiteChecker
{
    public bool IsTerminalCall(TerminalContinuationInliningRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = request.CallerBody;
        var call = body.Instructions[request.CallIndex];
        var method = request.Inlining.Method;
        return method.Definition.IsStatic &&
            method.Signature.ReturnType == CliValueKind.Void &&
            call.Operation == CilOperation.Call &&
            request.CallIndex + 1 < body.Instructions.Length &&
            call.NextOffset == body.Instructions[request.CallIndex + 1].Offset &&
            request.InstructionEntryStacks.TryGetValue(call.Offset, out var callEntryStack) &&
            callEntryStack.Length == method.Signature.ParameterTypes.Length &&
            !request.Inlining.Body.Instructions.Any(instruction =>
                instruction.Operation == CilOperation.Return &&
                (!request.Inlining.InstructionEntryStacks.TryGetValue(
                    instruction.Offset,
                    out var returnStack) ||
                 !returnStack.IsEmpty));
    }
}
