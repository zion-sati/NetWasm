// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal sealed class ReturnedArgumentFinder : IReturnedArgumentFinder
{
    public int? Find(StructuredBlockDefinition block, int index, StructResultShape? returnShape, FieldArgument fieldArgument)
    {
        if (returnShape is null || returnShape.Type.CanonicalName != fieldArgument.Shape.Type.CanonicalName)
        {
            return null;
        }
        var instructions = block.Instructions;
        var next = index + 1;
        while (next < instructions.Length && instructions[next].Operation == CilOperation.Nop)
        {
            next++;
        }
        // The ret is the block's exit, after its instructions.
        return next == instructions.Length &&
            block.Exit is StructuredTerminalExit { Instruction: { Operation: CilOperation.Return } exit }
            ? exit.Offset
            : null;
    }
}
