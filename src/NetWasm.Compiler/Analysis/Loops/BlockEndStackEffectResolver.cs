// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IBlockEndStackEffectResolver
{
    // How many values an instruction pops and pushes, with height values on the stack before it: the stack effect
    // resolver's answer, or for an instruction that ends a block the operands it takes (a leave and an endfinally empty
    // the stack, a return takes a value when the method returns one). Null for an instruction whose effect is unknown,
    // such as a call to a method no one resolves.
    (int Pops, int Pushes)? Resolve(CilInstruction instruction, int height, bool returnsValue);
}

// An Adapter: the instructions IStackEffectResolver leaves open are those whose effect depends on the stack or the method.
// The control transfers whose effect is fixed come from CilStackEffects; this counts the rest as operands taken: a leave
// and an endfinally empty the stack, a return takes its value when the method returns one.
internal sealed class BlockEndStackEffectResolver(IStackEffectResolver stackEffects) : IBlockEndStackEffectResolver
{
    private readonly IStackEffectResolver _stackEffects = stackEffects ?? throw new ArgumentNullException(nameof(stackEffects));

    public (int Pops, int Pushes)? Resolve(CilInstruction instruction, int height, bool returnsValue) =>
        _stackEffects.Resolve(instruction ?? throw new ArgumentNullException(nameof(instruction))) ??
        CilStackEffects.OfControlTransfer(instruction) ?? instruction.Operation switch
        {
            CilOperation.Leave or CilOperation.EndFinally => (height, 0),
            CilOperation.Return => (returnsValue ? 1 : 0, 0),
            _ => null,
        };
}
