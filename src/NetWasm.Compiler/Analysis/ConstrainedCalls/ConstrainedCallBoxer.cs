// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

// Each boxed call's prefix becomes: the arguments into new locals, the value
// at the receiver's address boxed, and the arguments back on the stack.
internal sealed class ConstrainedCallBoxer : IConstrainedCallBoxer
{
    public CilMethodBody Box(CilMethodBody body, IReadOnlyList<BoxedConstrainedCall> sites)
    {
        var locals = body.Locals.ToBuilder();
        var signatureTypes = body.LocalSignatureTypes.ToBuilder();
        var replacements = body.Instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var (prefix, type, arguments) in sites)
        {
            var first = locals.Count;
            foreach (var argument in arguments)
            {
                locals.Add(argument.StackKind);
                signatureTypes.Add(argument);
            }
            var sequence = new List<CilInstruction>();
            for (var argument = arguments.Length - 1; argument >= 0; argument--)
            {
                sequence.Add(Instruction(CilOperation.StoreLocal, new CilOperand.Index(first + argument)));
            }
            sequence.Add(Instruction(CilOperation.LoadObject, new CilOperand.TypeIdentity(type)));
            sequence.Add(Instruction(CilOperation.Box, new CilOperand.TypeIdentity(type)));
            for (var argument = 0; argument < arguments.Length; argument++)
            {
                sequence.Add(Instruction(CilOperation.LoadLocal, new CilOperand.Index(first + argument)));
            }
            replacements[prefix] = sequence;
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = signatureTypes.ToImmutable(),
        };
    }

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
