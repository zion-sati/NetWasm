// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>
/// Selects what <see cref="ControlFlow.MethodBodyFacts"/> and the module's planners look for in every method: the types it makes
/// Type objects of, the constant data it reads in place, its string literals, arrays with lower bounds, and its calls of
/// intrinsics, of delegates and through native function pointers.
/// </summary>
internal sealed class KeptInstructionSelector(IRuntimeIntrinsicRegistry intrinsics) : IKeptInstructionSelector
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool Selects(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation switch
        {
            CilOperation.MaterializeType or CilOperation.GetObjectType or CilOperation.CreateReadOnlySpanFromRva or
                CilOperation.LoadStaticDataElement or CilOperation.NewBoundedRectangularArray => true,
            CilOperation.Call or CilOperation.CallVirtual or CilOperation.LoadFunction or CilOperation.LoadVirtualFunction =>
                // One that names its method by definition alone may name a delegate's.
                instruction.Operand is not CilOperand.MethodInstance { Value: var called } || CallsOrConvertsDelegate(called) ||
                    _intrinsics.TryGetIntrinsic(called.Definition.Key, out _),
            _ => instruction.Operand is CilOperand.UserString or CilOperand.CallSite { Unmanaged: true },
        };
    }

    // The compiler warns of a conversion that does not name the delegate's type.
    private static bool CallsOrConvertsDelegate(MethodInstanceModel called) =>
        called.Definition.Name == "Invoke" || UntypedDelegateConversion.Is(called);
}
