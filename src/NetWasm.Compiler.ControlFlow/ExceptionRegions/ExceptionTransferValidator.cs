// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal sealed class ExceptionTransferValidator : IExceptionTransferValidator
{
    public void Validate(CilMethodBody body, ExceptionZoneIndex zones)
    {
        foreach (var instruction in body.Instructions)
        {
            // Only these instructions and branches depend on the zones around them.
            if (instruction.Operation is not (CilOperation.EndFilter or CilOperation.EndFinally or
                    CilOperation.Rethrow or CilOperation.Return) &&
                instruction.Operand is not CilOperand.BranchTarget)
            {
                continue;
            }
            var source = instruction.Offset;
            if (instruction.Operation == CilOperation.EndFilter && !zones.InFilter(source))
            {
                throw ExceptionRegionDiagnostics.Invalid(
                    body,
                    instruction.Offset,
                    "endfilter appears outside an exception filter");
            }
            if (instruction.Operation == CilOperation.EndFinally && !zones.InFinallyOrFault(source))
            {
                throw ExceptionRegionDiagnostics.Invalid(
                    body,
                    instruction.Offset,
                    "endfinally appears outside a finally or fault handler");
            }
            if (instruction.Operation == CilOperation.Rethrow && !zones.InCatch(source))
            {
                throw ExceptionRegionDiagnostics.Invalid(
                    body,
                    instruction.Offset,
                    "rethrow appears outside a catch handler");
            }
            // A lowered runtime-async method's suspension leaves its protected blocks by returning, running none of
            // their handlers; it never starts in a handler.
            if (instruction.Operation == CilOperation.Return && zones.InAny(source) &&
                !(instruction.Suspends && zones.OnlyInTries(source)))
            {
                throw ExceptionRegionDiagnostics.Invalid(
                    body,
                    instruction.Offset,
                    "return exits a protected exception region");
            }

            if (instruction.Operand is not CilOperand.BranchTarget { Offset: var target }) continue;
            if (instruction.Operation == CilOperation.Leave)
            {
                ValidateLeave(body, instruction, zones, target);
                continue;
            }
            if (zones.Same(source, target))
            {
                continue;
            }
            // The clause checks reject transfers originating inside a filter,
            // so every transfer reaching this point starts outside one.
            if (zones.InFilter(target))
            {
                throw ExceptionRegionDiagnostics.Invalid(
                    body,
                    instruction.Offset,
                    "branch enters an exception filter");
            }
            throw ExceptionRegionDiagnostics.Invalid(
                body,
                instruction.Offset,
                "branch crosses an exception-region boundary without leave");
        }
    }

    private static void ValidateLeave(
        CilMethodBody body,
        CilInstruction instruction,
        ExceptionZoneIndex zones,
        int target)
    {
        if (zones.LeavesFilterFinallyOrFault(instruction.Offset, target))
        {
            throw ExceptionRegionDiagnostics.Invalid(
                body,
                instruction.Offset,
                "leave originates in a filter, finally, or fault region");
        }
        // leave exits any number of enclosing blocks, none included, where it is a branch that
        // empties the stack (ECMA-335 III.3.46); it never enters one.
        if (zones.Enters(instruction.Offset, target))
        {
            throw ExceptionRegionDiagnostics.Invalid(
                body,
                instruction.Offset,
                "leave target does not exit to an enclosing exception region");
        }
    }
}
