// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Prefixes, which leave the stack as it is and must stand right before an instruction they apply to.
internal sealed class PrefixStackRule : IInstructionStackRule
{
    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.Constrained, CilOperation.Volatile, CilOperation.Readonly, CilOperation.Unaligned,
    ];

    public void Apply(EvaluationStack stack)
    {
        var instructions = stack.Body.Instructions;
        // Control does not fall off a method's end, so an instruction follows.
        var next = instructions[CilInstructionIndex.Of(instructions, stack.Instruction) + 1];
        switch (stack.Instruction.Operation)
        {
            // ECMA-335 III.2.1 as augmented for static virtual methods: call, callvirt or ldftn. A GetObjectType the
            // compiler made of a constrained GetType carries the constrained type itself, without the prefix, which the
            // call after it would otherwise take.
            case CilOperation.Constrained:
                if (next.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.LoadFunction))
                {
                    throw stack.Invalid("constrained. must immediately precede call, callvirt or ldftn");
                }
                break;
            case CilOperation.Volatile:
                if (!IsMemoryAccess(next.Operation)) throw stack.Invalid("volatile. must immediately precede a supported memory access");
                break;
            case CilOperation.Readonly:
                if (!IsElementAddress(next)) throw stack.Invalid("readonly. must immediately precede an array element address load");
                break;
            // unaligned.
            default:
                if (stack.Instruction.Operand is not CilOperand.Index { Value: 1 or 2 or 4 })
                {
                    throw stack.Invalid("unaligned. alignment must be 1, 2, or 4");
                }
                if (!IsMemoryAccess(next.Operation) &&
                    next.Operation is not (CilOperation.LoadFieldAddress or CilOperation.LoadStaticFieldAddress))
                {
                    throw stack.Invalid("unaligned. must immediately precede a supported memory access");
                }
                break;
        }
    }

    private static bool IsMemoryAccess(CilOperation operation) => operation is
        CilOperation.LoadField or CilOperation.StoreField or
        CilOperation.LoadStaticField or CilOperation.StoreStaticField or
        CilOperation.LoadObject or CilOperation.StoreObject or
        CilOperation.CopyBlock or CilOperation.InitializeBlock;

    // ECMA-335 III.2.3 also permits the runtime-provided array Address call before it is lowered to our
    // rectangular-address operation.
    private static bool IsElementAddress(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadArrayElementAddress or CilOperation.LoadRectangularArrayElementAddress ||
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance method } &&
        method.Value.DeclaringType.Shape == CliTypeShape.Array &&
        method.Value.Definition is { Name: "Address", IsStatic: false };
}
