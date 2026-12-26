// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A type test, a cast and an unboxing read the type id of the object they are given, the instructions that load, store,
// clear or measure a value read its layout, and a constrained prefix picks the method its call runs (a call that needs a
// box of the value has a box instruction by now, ConstrainedCallRewriter). All of them only name their type: none makes
// its Type object, and one that finds an object of the type finds what another instruction made. A constrained GetType
// is the analyzer's own to record. Every other instruction counts as making it.
internal sealed class OperandTypeObjectClassifier : IOperandTypeObjectClassifier
{
    public bool Classify(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation is not (
            CilOperation.IsInstance or CilOperation.CastClass or CilOperation.Unbox or CilOperation.UnboxAny or
            CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.CopyObject or
            CilOperation.InitializeObject or CilOperation.DefaultValue or CilOperation.SizeOf or
            CilOperation.LoadArrayElement or CilOperation.StoreArrayElement or CilOperation.LoadArrayElementAddress or
            CilOperation.LoadArrayElementReference or CilOperation.StoreArrayElementReference or
            CilOperation.LoadRectangularArrayElement or CilOperation.StoreRectangularArrayElement or
            CilOperation.LoadRectangularArrayElementAddress or CilOperation.Constrained or
            CilOperation.GetObjectType);
    }
}
