// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// The effect an opcode declares. What it leaves is not a constant.
internal sealed class DeclaredStackEffectReader : IInstructionStackEffectReader
{
    private static readonly ImmutableArray<object?> Unknown = [null];

    public InstructionStackEffect Read(MethodCode code, RawCilInstruction instruction, ConstantStack stack) =>
        new(Popped(instruction.OpCode), instruction.OpCode.StackBehaviourPush == StackBehaviour.Push0 ? [] : Unknown);

    private static int Popped(OpCode operation) => operation.StackBehaviourPop switch
    {
        StackBehaviour.Pop1 or StackBehaviour.Popi or StackBehaviour.Popref => 1,
        StackBehaviour.Pop1_pop1 or StackBehaviour.Popi_pop1 or StackBehaviour.Popi_popi or StackBehaviour.Popi_popi8 or
            StackBehaviour.Popi_popr4 or StackBehaviour.Popi_popr8 or StackBehaviour.Popref_pop1 or StackBehaviour.Popref_popi => 2,
        StackBehaviour.Popi_popi_popi or StackBehaviour.Popref_popi_popi or StackBehaviour.Popref_popi_popi8 or
            StackBehaviour.Popref_popi_popr4 or StackBehaviour.Popref_popi_popr8 or StackBehaviour.Popref_popi_popref or
            StackBehaviour.Popref_popi_pop1 => 3,
        // Pop0, and ret, whose value nothing reads.
        _ => 0,
    };
}
