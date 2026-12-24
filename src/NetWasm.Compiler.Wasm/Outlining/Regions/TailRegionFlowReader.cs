// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal sealed class TailRegionFlowReader(IOutlineOpenerChecker openers, IOutlineBranchReader branches)
    : ITailRegionFlowReader
{
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Else = 0x05;
    private const byte Try = 0x06;
    private const byte Catch = 0x07;
    private const byte Rethrow = 0x09;
    private const byte End = 0x0B;
    private const byte Branch = 0x0C;
    private const byte BranchIf = 0x0D;
    private const byte BranchTable = 0x0E;
    private const byte Return = 0x0F;
    private const byte ReturnCall = 0x12;
    private const byte ReturnCallIndirect = 0x13;
    private const byte Delegate = 0x18;
    private const byte CatchAll = 0x19;
    private const byte TryTable = 0x1F;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte LocalTee = 0x22;
    private const byte BranchOnNull = 0xD5;
    private const byte BranchOnNonNull = 0xD6;

    private readonly IOutlineOpenerChecker _openers = openers ?? throw new ArgumentNullException(nameof(openers));
    private readonly IOutlineBranchReader _branches = branches ?? throw new ArgumentNullException(nameof(branches));

    public TailRegionFlow Read(OutlineBodyState state, WasmOutlineRegion region, TailRegionBounds bounds)
    {
        var body = state.Body;
        var written = state.Written;
        var instructions = body.Instructions;
        var inputs = new SortedSet<int>();
        var used = new SortedSet<int>();
        var writes = new List<int>();
        var writtenAnywhere = new HashSet<int>();
        var readsInside = new Dictionary<int, int>();
        var exits = new SortedSet<int>();
        var returns = false;
        var tailCalls = false;
        // Each open construct's first entry in writes: the writes made inside it, which count only until its end or
        // else.
        var open = new Stack<int>();
        for (var instruction = region.Start + region.DropLeading; instruction <= region.End; instruction++)
        {
            var current = instructions[instruction];
            // At Start, only constructs opened before it are open, all outside the region's depth: an else or end at
            // the region's depth belongs to a construct the region opened.
            if (current.Depth < bounds.Depth)
            {
                throw OutlineFailure.Of(region, $"closes at instruction {instruction} a construct it did not open");
            }
            switch (current.Opcode)
            {
                case Try or Catch or CatchAll or Delegate or Rethrow:
                    throw OutlineFailure.Of(region, $"holds legacy exception handling at instruction {instruction}");
                case LocalGet:
                    {
                        var local = OutlineOperands.Local(body, instruction);
                        used.Add(local);
                        readsInside[local] = readsInside.GetValueOrDefault(local) + 1;
                        if (!written[local]) inputs.Add(local);
                        break;
                    }
                case LocalSet or LocalTee:
                    {
                        var local = OutlineOperands.Local(body, instruction);
                        used.Add(local);
                        writtenAnywhere.Add(local);
                        if (!written[local])
                        {
                            written[local] = true;
                            writes.Add(local);
                        }
                        break;
                    }
                case Block or Loop or If or TryTable:
                    _openers.Check(body, region, bounds, instruction);
                    open.Push(writes.Count);
                    break;
                case Else:
                    Forget(written, writes, open.Peek());
                    break;
                case End:
                    Forget(written, writes, open.Pop());
                    break;
                case Branch or BranchIf or BranchTable or BranchOnNull or BranchOnNonNull:
                    returns |= _branches.Read(body, region, bounds, instruction, exits);
                    break;
                case Return:
                    returns = true;
                    break;
                case ReturnCall or ReturnCallIndirect:
                    returns = true;
                    tailCalls = true;
                    break;
            }
        }

        // The region's writes at its own depth still count; the walk's state is cleared for the next region.
        foreach (var local in writes) written[local] = false;
        return new(inputs, used, writtenAnywhere, readsInside, exits, returns, tailCalls);
    }

    // Writes made since a construct opened count no longer.
    private static void Forget(bool[] written, List<int> writes, int first)
    {
        for (var write = first; write < writes.Count; write++) written[writes[write]] = false;
        writes.RemoveRange(first, writes.Count - first);
    }
}
