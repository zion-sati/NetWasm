// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// An address taken as anything but an address: by a conversion to a native int, a difference of two addresses, a block copy,
// or a local, argument or result of another kind.
internal sealed class ConvertedAddressDetector(IStackEffectResolver effects, IArgumentTypeReader argumentTypes) : IAddressEscapeDetector
{
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IArgumentTypeReader _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));

    public bool Detect(AddressedCode code, int index)
    {
        ArgumentNullException.ThrowIfNull(code);
        var instruction = code.Block[index];
        var stack = code.Stacks[instruction.Offset];
        var effect = _effects.Resolve(instruction) ?? CilStackEffects.OfControlTransfer(instruction);
        var taken = stack.Skip(stack.Length - (effect?.Pops ?? stack.Length)).Count(static kind => kind == CliValueKind.ManagedAddress);
        return taken > 0 && !StaysAddress(code, instruction, taken);
    }

    private bool StaysAddress(AddressedCode code, CilInstruction instruction, int taken) => instruction.Operation switch
    {
        CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.StoreField or
            CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.CopyObject or CilOperation.InitializeObject or
            CilOperation.Duplicate or CilOperation.Pop or
            CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject or
            CilOperation.CompareEqual or CilOperation.CompareGreaterThanUnsigned or CilOperation.CompareLessThanUnsigned or
            CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualUnsigned => true,
        CilOperation.Add or CilOperation.Subtract => taken == 1,
        CilOperation.StoreLocal => code.Body.Locals[Index(instruction)] == CliValueKind.ManagedAddress,
        CilOperation.StoreArgument => _argumentTypes.Read(code.Of.Callee, Index(instruction))!.StackKind == CliValueKind.ManagedAddress,
        CilOperation.Return => code.Of.Callee.Signature.ReturnSignatureType.StackKind == CliValueKind.ManagedAddress,
        _ => false,
    };

    private static int Index(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
