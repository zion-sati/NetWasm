// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

/// <summary>The blocks around the instruction a body is read at, and the calls that run on every turn of their loop.</summary>
/// <remarks>
/// A turn can miss a call that stands in an if, and one behind a branch to the end of a block around it or to the loop's next turn. A branch out of the
/// loop ends the turns, so it makes none miss the calls behind it.
/// </remarks>
internal sealed class WasmOpenBlocks
{
    private readonly List<Block> _blocks = [];
    private readonly List<(int Offset, Loop Loop)> _calls = [];

    // In the order of the calls, once every block is closed.
    public IReadOnlyList<WasmLoopCall> LoopCalls => [.. _calls.Select(static call => new WasmLoopCall(call.Offset, call.Loop.Length))];

    public void Open(byte opcode, int offset)
    {
        _blocks.Add(new(opcode == WasmSharedFunctionCode.Loop ? new Loop(offset) : Innermost));
        if (opcode == WasmSharedFunctionCode.If) _blocks[^1].LetMiss();
    }

    // The function's own end closes no block.
    public void Close(int next)
    {
        if (_blocks.Count == 0) return;
        _blocks[^1].Close(next);
        _blocks.RemoveAt(_blocks.Count - 1);
    }

    // The label behind the outermost block is the function's end.
    public void Branch(uint label)
    {
        if (label < _blocks.Count) _blocks[^(int)(label + 1)].LetMiss();
    }

    public void Call(int offset)
    {
        if (Innermost is { Missable: 0 } loop) _calls.Add((offset, loop));
    }

    private Loop? Innermost => _blocks.Count > 0 ? _blocks[^1].Loop : null;

    private sealed class Loop(int start)
    {
        // The open blocks of this loop whose remaining instructions a turn can miss, itself among them.
        public int Missable { get; set; }

        public int Length { get; private set; }

        public void End(int next) => Length = next - start;
    }

    // A block and the innermost loop it belongs to, which is itself for a loop.
    private sealed class Block(Loop? loop)
    {
        private bool _missable;

        public Loop? Loop => loop;

        public void LetMiss()
        {
            if (_missable || loop is null) return;
            _missable = true;
            loop.Missable++;
        }

        // Of the blocks of a loop its own closes last.
        public void Close(int next)
        {
            if (loop is null) return;
            if (_missable) loop.Missable--;
            loop.End(next);
        }
    }
}
