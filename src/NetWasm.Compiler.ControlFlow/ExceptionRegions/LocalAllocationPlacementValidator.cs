// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal sealed class LocalAllocationPlacementValidator : ILocalAllocationPlacementValidator
{
    public void Validate(CilMethodBody body, ExceptionZoneIndex zones)
    {
        // ECMA-335 III.3.47 forbids localloc in a filter, catch, finally or fault, and CoreCLR's JIT refuses it there. A
        // try inside one of them is in it too; a try that no handler holds may allocate.
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operation == CilOperation.LocalAllocate && zones.InAny(instruction.Offset) &&
                !zones.OnlyInTries(instruction.Offset))
            {
                throw ExceptionRegionDiagnostics.Invalid(
                    body,
                    instruction.Offset,
                    "localloc appears within an exception filter or handler");
            }
        }
    }
}
