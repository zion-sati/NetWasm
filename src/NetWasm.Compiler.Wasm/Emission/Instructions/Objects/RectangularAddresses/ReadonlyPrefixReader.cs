// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;

internal sealed class ReadonlyPrefixReader : IReadonlyPrefixReader
{
    public bool Read(InstructionEmissionRequest request)
    {
        var instructions = request.Header.Instructions;
        for (var index = 1; index < instructions.Length; index++)
        {
            if (instructions[index].Offset == request.Instruction.Offset)
            {
                return instructions[index - 1].Operation == CilOperation.Readonly;
            }
        }

        return false;
    }
}
