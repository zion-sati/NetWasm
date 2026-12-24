// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;

// What an instruction pops and pushes on the walk: the shared tables' numbers (CilStackEffects, its fixed control
// transfers too); a call's, from the method or signature it names; and the walk's own count for the instructions
// that leave the stack as it was: a return takes what is on it, which valid IL leaves as the result or nothing, and a
// leave and an endfinally take nothing here (the walk starts a leave's target empty). CilAddressUses,
// OperandProducerFinder and the stack types read this count too.
internal static class CilWalkEffects
{
    internal static (int Pops, int Pushes)? Of(CilInstruction instruction, int depth) => instruction.Operation switch
    {
        CilOperation.Leave or CilOperation.EndFinally => (0, 0),
        CilOperation.Return => (depth, 0),
        CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject
            when instruction.Operand is CilOperand.MethodInstance { Value: var called } =>
            called.CallStackEffect(instruction.Operation),
        // The arguments, then the function pointer (as TypedStackValidator counts a calli).
        CilOperation.CallIndirect when instruction.Operand is CilOperand.CallSite { Signature: var signature } =>
            signature.IndirectCallStackEffect(),
        _ => CilStackEffects.Of(instruction) ?? CilStackEffects.OfControlTransfer(instruction),
    };
}
