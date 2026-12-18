// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

// Reads a body's code as the operand scanner decodes it, so an opcode's byte inside an operand is not one, keeping the
// constructs open at each point: a call made while a loop is open is a call in a loop, and one made while an if is
// open is a call in an if's arm. The legacy try opens a protected region too, though the compiler does not write it.
internal sealed class WasmProtectedRegionScanner : IWasmProtectedRegionScanner
{
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Try = 0x06;
    private const byte End = 0x0B;
    private const byte Call = 0x10;
    private const byte ReturnCall = 0x12;
    private const byte TryTable = 0x1F;

    public WasmProtectedRegionFacts Scan(ReadOnlySpan<byte> body)
    {
        var open = new Stack<byte>();
        var loops = 0;
        var ifs = 0;
        var holds = false;
        var inLoops = new HashSet<uint>();
        var inArms = new HashSet<uint>();
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        var position = WasmIndexOperandScanner.CodeStart(body);
        while (position < body.Length)
        {
            var opcode = body[position];
            operands.Clear();
            var next = WasmIndexOperandScanner.Next(body, position, operands);
            switch (opcode)
            {
                case Block:
                    open.Push(opcode);
                    break;
                case If:
                    open.Push(opcode);
                    ifs++;
                    break;
                case Loop:
                    open.Push(opcode);
                    loops++;
                    break;
                case TryTable or Try:
                    open.Push(opcode);
                    holds = true;
                    break;
                case End when open.Count != 0:
                    switch (open.Pop())
                    {
                        case Loop: loops--; break;
                        case If: ifs--; break;
                    }
                    break;
                case Call or ReturnCall:
                    if (loops != 0) inLoops.Add(operands[0].Index);
                    if (ifs != 0) inArms.Add(operands[0].Index);
                    break;
            }
            position = next;
        }
        return new(holds, inLoops, inArms);
    }
}
