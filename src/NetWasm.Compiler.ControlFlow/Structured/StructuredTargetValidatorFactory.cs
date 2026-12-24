// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured.Targets;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal static class StructuredTargetValidatorFactory
{
    public static IStructuredTargetValidator Create()
    {
        var occurrences = new StructuredOccurrenceValidator();
        return new StructuredTargetValidator(
            new StructuredBlockTableValidator(),
            new StructuredLeafValidator(occurrences),
            new StructuredRegionValidator(occurrences, new StructuredTransferEndValidator()),
            new StructuredHandlerEndValidator());
    }
}
