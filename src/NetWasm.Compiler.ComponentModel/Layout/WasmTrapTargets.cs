// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Answers, for the blocks of one function body, whether a branch to a block can only trap: the code from where the
/// branch lands (after the block's end, or at a loop's head) is straight-line code and calls that run into
/// unreachable, passing at most the ends of enclosing blocks, with no branch, return, else or block on the way.
/// </summary>
internal sealed class WasmTrapTargets
{
    private const byte Unreachable = 0x00;
    private const byte Nop = 0x01;
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Try = 0x06;
    private const byte End = 0x0B;
    private const byte Call = 0x10;
    private const byte CallIndirect = 0x11;
    private const byte Delegate = 0x18;
    private const byte TryTable = 0x1F;

    // Where a branch to the block opened at an instruction lands, by that instruction's index; a block whose end the
    // body lacks lands past the body, where nothing traps.
    private readonly Dictionary<int, int> _landings;
    // Whether control from an instruction, by its index, can only trap; one more entry, false, for past the body.
    private readonly bool[] _onlyTraps;

    private WasmTrapTargets(Dictionary<int, int> landings, bool[] onlyTraps)
    {
        _landings = landings;
        _onlyTraps = onlyTraps;
    }

    public static WasmTrapTargets Of(IReadOnlyList<WasmBodyInstruction> instructions)
    {
        var count = instructions.Count;
        var onlyTraps = new bool[count + 1];
        for (var index = count - 1; index >= 0; index--)
        {
            onlyTraps[index] = instructions[index].Opcode switch
            {
                Unreachable => true,
                // An end falls through to what follows its block; past the body's last end, the function returns.
                End or Nop or Call or CallIndirect => onlyTraps[index + 1],
                var opcode => WasmStraightLineEffects.TryGet(opcode, out _, out _) && onlyTraps[index + 1],
            };
        }
        var landings = new Dictionary<int, int>();
        var open = new Stack<int>();
        for (var index = 0; index < count; index++)
        {
            switch (instructions[index].Opcode)
            {
                case Loop:
                    landings[index] = index + 1;
                    open.Push(index);
                    break;
                case Block or If or Try or TryTable:
                    landings[index] = count;
                    open.Push(index);
                    break;
                case End or Delegate when open.Count > 0:
                    var opener = open.Pop();
                    if (instructions[opener].Opcode != Loop) landings[opener] = index + 1;
                    break;
            }
        }
        return new(landings, onlyTraps);
    }

    // Whether a branch to the block opened at an instruction, by its index, can only trap. The function's own block
    // (a negative index) is no such block: a branch to it returns.
    public bool OnlyTraps(int opener) => opener >= 0 && _onlyTraps[_landings[opener]];
}
