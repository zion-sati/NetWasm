// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

// Without regions there are no zones or filters: the instructions that need one are
// invalid, and every branch, leave included, stays where it starts.
internal sealed class UnprotectedBodyValidator : IUnprotectedBodyValidator
{
    public void Validate(CilMethodBody body)
    {
        foreach (var instruction in body.Instructions)
        {
            var message = instruction.Operation switch
            {
                CilOperation.EndFilter => "endfilter appears outside an exception filter",
                CilOperation.EndFinally => "endfinally appears outside a finally or fault handler",
                CilOperation.Rethrow => "rethrow appears outside a catch handler",
                _ => null,
            };
            if (message is not null)
                throw ExceptionRegionDiagnostics.Invalid(body, instruction.Offset, message);
        }
    }
}
