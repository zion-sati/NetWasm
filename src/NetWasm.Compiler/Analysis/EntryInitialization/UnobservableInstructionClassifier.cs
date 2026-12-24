// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

// An instruction that reads and writes no memory but the method's own arguments and locals, calls nothing,
// allocates nothing and cannot throw, so moving an initializer from after it to before it changes nothing the
// program can see. A static field's address counts only where it needs no check, which its caller asks first; a read of
// a static field does not, since an initializer may write any static field.
internal sealed class UnobservableInstructionClassifier : IUnobservableInstructionClassifier
{
    public bool Classify(CilInstruction instruction) =>
        (instruction ?? throw new ArgumentNullException(nameof(instruction))).Operation switch
        {
            CilOperation.Nop or CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.StoreArgument or
                CilOperation.LoadLocal or CilOperation.LoadLocalAddress or CilOperation.StoreLocal or CilOperation.LoadInt32 or
                CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull or
                CilOperation.LoadString or CilOperation.Duplicate or CilOperation.Pop or CilOperation.Add or
                CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or CilOperation.BitwiseOr or
                CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or
                CilOperation.ShiftRightUnsigned or CilOperation.Negate or CilOperation.OnesComplement or
                CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
                CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or
                CilOperation.ConvertFloat32 or CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned or
                CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or CilOperation.Branch or
                CilOperation.Switch or CilOperation.LoadFunction or CilOperation.LoadStaticFieldAddress or
                (>= CilOperation.BranchIfTrue and <= CilOperation.BranchIfLessThanOrEqualUnsigned) => true,
            _ => false,
        };
}
