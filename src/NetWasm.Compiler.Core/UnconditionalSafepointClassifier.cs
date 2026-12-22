// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

public sealed class UnconditionalSafepointClassifier : IUnconditionalSafepointClassifier
{
    public bool RequiresRootDecision(CilInstruction instruction) =>
        instruction.Operation is
            CilOperation.NewObject or
            CilOperation.NewArray or
            CilOperation.NewRectangularArray or
            CilOperation.NewBoundedRectangularArray or
            CilOperation.Box or
            CilOperation.CallIndirect ||
        instruction.Operation is CilOperation.MaterializeType or CilOperation.GetObjectType &&
            !CilTypeMaterialization.UsesStaticTypeObject(instruction);
}
