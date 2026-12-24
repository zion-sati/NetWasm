// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal sealed class TailRegionBoundsReader : ITailRegionBoundsReader
{
    private const byte Unreachable = 0x00;
    private const byte Else = 0x05;
    private const byte Try = 0x06;
    private const byte Throw = 0x08;
    private const byte ThrowRef = 0x0A;
    private const byte End = 0x0B;
    private const byte Branch = 0x0C;
    private const byte BranchTable = 0x0E;
    private const byte Return = 0x0F;
    private const byte ReturnCall = 0x12;
    private const byte ReturnCallIndirect = 0x13;
    private const byte TryTable = 0x1F;

    public TailRegionBounds Read(WasmBody body, WasmOutlineRegion region)
    {
        var instructions = body.Instructions;
        if (region.End < region.Start + region.DropLeading || region.End >= instructions.Length - 1)
        {
            throw OutlineFailure.Of(region, $"ends at instruction {region.End}, outside the body or before its dropped calls end");
        }
        var depth = instructions[region.Start].Depth;
        // The construct open at each depth around the region, outermost first.
        var around = new int[depth];
        for (var opener = instructions[region.Start].Enclosing; opener >= 0; opener = instructions[opener].Enclosing)
        {
            around[instructions[opener].Depth] = opener;
        }
        var underTry = around.Any(opener => instructions[opener].Opcode is TryTable or Try);
        if (instructions[region.End].Depth != depth)
        {
            throw OutlineFailure.Of(region, $"ends at depth {instructions[region.End].Depth}, not its start's {depth}");
        }
        // A region that ends in an instruction that falls through ends at its block's last instruction: it falls into
        // the block's end or else, a way out to the construct around it, or into the function's end, its return.
        var next = instructions[region.End + 1];
        var fallsThrough = instructions[region.End].Opcode is not (Unreachable or Throw or ThrowRef or Branch or
            BranchTable or Return or ReturnCall or ReturnCallIndirect);
        if (fallsThrough && !(next.Opcode is End or Else && next.Depth == depth - 1 || region.End + 1 == instructions.Length - 1))
        {
            throw OutlineFailure.Of(region, $"ends in 0x{instructions[region.End].Opcode:x2}, which falls through, not into its block's end");
        }
        return new(depth, around, underTry, fallsThrough);
    }
}
