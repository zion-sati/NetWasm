// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReachableMethods;

// A body a whole-program reduction rewrote is optimized again when the reduction asks for it (OptimizesAgain, as an
// attribute query's answer, an empty array a foreach goes over); when it turned a virtual await back into reads of the task
// through its address (VirtualDirectCallProgramReducer), so those reads inline and the task splits; and when it named a
// GetType() exactly (SoleAllocatedTypeProgramReducer), so the branch it decides goes, and struct locals and arguments that
// only that branch kept whole split.
internal sealed class ReoptimizationClassifier : IReoptimizationClassifier
{
    public bool Needs(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.OptimizesAgain || ReadsAwaitedTaskAtAddress(body) || NamesObjectTypeExactly(body);
    }

    private static bool NamesObjectTypeExactly(CilMethodBody body) =>
        body.Instructions.Any(instruction => CilTypeMaterialization.IsExactObjectType(instruction));

    private static bool ReadsAwaitedTaskAtAddress(CilMethodBody body) => body.Instructions.Any(instruction =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } &&
        method.Definition.Name is "IsCompletedAt" or "GetResultAt");
}
