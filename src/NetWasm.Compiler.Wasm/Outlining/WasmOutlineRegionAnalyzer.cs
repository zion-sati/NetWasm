// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Outlining;

/// <summary>
/// Plans how one body's regions move into functions of their own (WasmOutlinePlan), and fails a region that cannot move
/// as it is: one that closes a construct it did not open, holds legacy exception handling, falls through anywhere but
/// into its block's end (out of a block with no results that is not a loop), branches out of itself with values or
/// through br_table, br_on_null, br_on_non_null or a try_table's catch, tail-calls where the function returns more than
/// the body's results, or keeps a local the body reads that is not a number or vector. An input is a local the region
/// may read before it writes it. A local written inside a construct counts as written only until the construct's end,
/// as WebAssembly's validation counts a non-defaultable local's initialization, so an input may be one the region
/// always writes first; the body passes it in all the same. Under a try_table or a legacy try, a handler may read what
/// the region wrote before an exception left it, which the function's locals no longer hold: unless the region says no
/// handler does (HandlersIgnoreRegionWrites), a local it writes must not be read outside it.
/// </summary>
internal static class WasmOutlineRegionAnalyzer
{
    private const byte Unreachable = 0x00;
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Else = 0x05;
    private const byte Try = 0x06;
    private const byte Catch = 0x07;
    private const byte Throw = 0x08;
    private const byte Rethrow = 0x09;
    private const byte ThrowRef = 0x0A;
    private const byte End = 0x0B;
    private const byte Branch = 0x0C;
    private const byte BranchIf = 0x0D;
    private const byte BranchTable = 0x0E;
    private const byte Return = 0x0F;
    private const byte Call = 0x10;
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
    private const byte EmptyBlockType = 0x40;

    // The plans of a body's regions, in body order. takesAndReturnsNothing says whether a function, by its index, takes
    // and returns nothing, as a dropped call's must.
    public static ImmutableArray<WasmOutlinePlan> Plan(
        WasmBody body, ImmutableArray<WasmOutlineRegion> regions, Func<uint, bool> takesAndReturnsNothing)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(takesAndReturnsNothing);
        // Each local's local.gets in the whole body, and whether a local counts as written at the instruction a
        // region's walk is at, cleared after each region.
        var reads = new int[body.Locals.Length];
        for (var instruction = 0; instruction < body.Instructions.Length; instruction++)
        {
            if (body.Instructions[instruction].Opcode == LocalGet) reads[Local(body, instruction)]++;
        }
        var written = new bool[body.Locals.Length];
        var plans = ImmutableArray.CreateBuilder<WasmOutlinePlan>(regions.Length);
        var after = 0;
        foreach (var region in regions)
        {
            if (region.Start < after) throw Failure(region, "overlaps the region before it or comes before it");
            CheckDrops(body, region, takesAndReturnsNothing);
            switch (region.Kind)
            {
                case WasmOutlineRegionKind.Kept:
                    plans.Add(new(region, body.Instructions[region.Start].Depth, [], [], [], false, []));
                    after = region.Start + region.DropLeading;
                    break;
                case WasmOutlineRegionKind.Tail:
                    plans.Add(Tail(body, region, reads, written));
                    after = region.End + 1;
                    break;
                default:
                    throw Failure(region, "is of no kind the outliner knows");
            }
        }
        return plans.MoveToImmutable();
    }

    // Checks that the region's leading instructions are calls the body can drop.
    private static void CheckDrops(WasmBody body, WasmOutlineRegion region, Func<uint, bool> takesAndReturnsNothing)
    {
        var instructions = body.Instructions;
        if (region.DropLeading < 0 || region.Start < 0 || region.Start + region.DropLeading > instructions.Length - 1)
        {
            throw Failure(region, $"drops {region.DropLeading} instructions from {region.Start}, past the body");
        }
        for (var drop = region.Start; drop < region.Start + region.DropLeading; drop++)
        {
            if (instructions[drop].Opcode != Call || !takesAndReturnsNothing(instructions[drop].Index))
            {
                throw Failure(region, $"drops instruction {drop}, which is no call of a function that takes and returns nothing");
            }
        }
    }

    private static WasmOutlinePlan Tail(WasmBody body, WasmOutlineRegion region, int[] reads, bool[] written)
    {
        var instructions = body.Instructions;
        var labels = new List<uint>();
        if (region.End < region.Start + region.DropLeading || region.End >= instructions.Length - 1)
        {
            throw Failure(region, $"ends at instruction {region.End}, outside the body or before its dropped calls end");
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
            throw Failure(region, $"ends at depth {instructions[region.End].Depth}, not its start's {depth}");
        }
        // A region that ends in an instruction that falls through ends at its block's last instruction: it falls into
        // the block's end or else, a way out to the construct around it, or into the function's end, its return.
        var next = instructions[region.End + 1];
        var fallsThrough = instructions[region.End].Opcode is not (Unreachable or Throw or ThrowRef or Branch or
            BranchTable or Return or ReturnCall or ReturnCallIndirect);
        if (fallsThrough && !(next.Opcode is End or Else && next.Depth == depth - 1 || region.End + 1 == instructions.Length - 1))
        {
            throw Failure(region, $"ends in 0x{instructions[region.End].Opcode:x2}, which falls through, not into its block's end");
        }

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
            if (current.Depth < depth)
            {
                throw Failure(region, $"closes at instruction {instruction} a construct it did not open");
            }
            switch (current.Opcode)
            {
                case Try or Catch or CatchAll or Delegate or Rethrow:
                    throw Failure(region, $"holds legacy exception handling at instruction {instruction}");
                case LocalGet:
                    {
                        var local = Local(body, instruction);
                        used.Add(local);
                        readsInside[local] = readsInside.GetValueOrDefault(local) + 1;
                        if (!written[local]) inputs.Add(local);
                        break;
                    }
                case LocalSet or LocalTee:
                    {
                        var local = Local(body, instruction);
                        used.Add(local);
                        writtenAnywhere.Add(local);
                        if (!written[local])
                        {
                            written[local] = true;
                            writes.Add(local);
                        }
                        break;
                    }
                case Block or Loop or If:
                    BlockType(body, region, instruction);
                    open.Push(writes.Count);
                    break;
                case TryTable:
                    BlockType(body, region, instruction);
                    foreach (var label in CatchLabels(body, instruction, labels))
                    {
                        if (Target(current, label) < depth)
                        {
                            throw Failure(region, $"catches at instruction {instruction} into a construct outside it");
                        }
                    }
                    open.Push(writes.Count);
                    break;
                case Else:
                    Forget(written, writes, open.Peek());
                    break;
                case End:
                    Forget(written, writes, open.Pop());
                    break;
                case Branch or BranchIf or BranchTable or BranchOnNull or BranchOnNonNull:
                    labels.Clear();
                    WasmIndexOperandScanner.BranchLabels(body.Bytes, current.Offset, labels);
                    foreach (var label in labels)
                    {
                        var target = Target(current, label);
                        if (target >= depth) continue;
                        if (current.Opcode is not (Branch or BranchIf))
                        {
                            throw Failure(region, $"branches out of itself by 0x{current.Opcode:x2} at instruction {instruction}");
                        }
                        if (target < 0)
                        {
                            if (current.Opcode == BranchIf && !body.Results.IsEmpty)
                            {
                                throw Failure(region, $"returns the body's results by br_if at instruction {instruction}");
                            }
                            returns = true;
                            continue;
                        }
                        if (instructions[around[target]].Opcode != Loop && BlockTypeOf(body, around[target]) != EmptyBlockType)
                        {
                            throw Failure(region, $"branches out of itself with values at instruction {instruction}");
                        }
                        exits.Add(target);
                    }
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

        if (fallsThrough)
        {
            var target = depth - 1;
            if (target < 0) returns = true;
            else if (instructions[around[target]].Opcode == Loop)
            {
                throw Failure(region, "falls out of a loop's body, which no branch to the loop does");
            }
            else if (BlockTypeOf(body, around[target]) != EmptyBlockType)
            {
                throw Failure(region, "falls out of its block with values");
            }
            else exits.Add(target);
        }

        // The region's writes at its own depth still count; the walk's state is cleared for the next region.
        foreach (var local in writes) written[local] = false;
        // The locals the region writes that the body reads outside it.
        var readOutside = writtenAnywhere.Where(local => reads[local] > readsInside.GetValueOrDefault(local)).Order()
            .ToImmutableArray();
        var outputs = exits.Count == 0 ? [] : readOutside;
        if (underTry && !region.HandlersIgnoreRegionWrites && !readOutside.IsEmpty)
        {
            throw Failure(region, $"writes local {readOutside[0]} under a try_table, and the body reads it outside the region");
        }
        foreach (var output in outputs) inputs.Add(output);
        if (tailCalls && (!outputs.IsEmpty || exits.Count != 0))
        {
            throw Failure(region, "tail-calls, but returns more than the body's results");
        }
        foreach (var local in inputs.Concat(outputs))
        {
            if (body.Locals[local] is not (WasmValueType.I32 or WasmValueType.I64 or WasmValueType.F32 or
                WasmValueType.F64 or WasmValueType.V128))
            {
                throw Failure(region, $"passes local {local} of type 0x{(byte)body.Locals[local]:x2}, no number or vector");
            }
        }
        return new(region, depth, [.. inputs], outputs, [.. used.Where(local => !inputs.Contains(local))], returns,
            [.. exits])
        {
            FallsThrough = fallsThrough,
        };
    }

    // The construct a label names at an instruction, by its depth: -1 for the function's own block. A try_table's catch
    // labels name constructs around the try_table, as a branch's do around the branch.
    private static int Target(WasmBodyInstruction instruction, uint label) => instruction.Depth - 1 - (int)label;

    // Writes made since a construct opened count no longer.
    private static void Forget(bool[] written, List<int> writes, int first)
    {
        for (var write = first; write < writes.Count; write++) written[writes[write]] = false;
        writes.RemoveRange(first, writes.Count - first);
    }

    private static int Local(WasmBody body, int instruction)
    {
        var local = body.Instructions[instruction].Index;
        if (local >= body.Locals.Length)
        {
            throw new InvalidOperationException($"Instruction {instruction} names local {local}, past the body's {body.Locals.Length}.");
        }
        return (int)local;
    }

    private static void BlockType(WasmBody body, WasmOutlineRegion region, int instruction)
    {
        var type = BlockTypeOf(body, instruction);
        if (type is not (EmptyBlockType or (byte)WasmValueType.I32 or (byte)WasmValueType.I64 or (byte)WasmValueType.F32 or
            (byte)WasmValueType.F64 or (byte)WasmValueType.V128))
        {
            throw Failure(region, $"opens a construct with block type 0x{type:x2} at instruction {instruction}");
        }
    }

    private static byte BlockTypeOf(WasmBody body, int opener) => body.Bytes[body.Instructions[opener].Offset + 1];

    // A try_table's catch labels: each clause is a kind, a tag for catch and catch_ref, and a label.
    private static List<uint> CatchLabels(WasmBody body, int instruction, List<uint> labels)
    {
        var bytes = body.Bytes;
        var position = body.Instructions[instruction].Offset + 2;
        labels.Clear();
        var clauses = Unsigned(bytes, ref position);
        for (var clause = 0u; clause < clauses; clause++)
        {
            if (bytes[position++] is 0x00 or 0x01) Unsigned(bytes, ref position);
            labels.Add(Unsigned(bytes, ref position));
        }
        return labels;
    }

    private static uint Unsigned(byte[] bytes, ref int position)
    {
        uint value = 0;
        var shift = 0;
        byte current;
        do
        {
            current = bytes[position++];
            value |= (uint)(current & 0x7F) << shift;
            shift += 7;
        }
        while ((current & 0x80) != 0);
        return value;
    }

    private static InvalidOperationException Failure(WasmOutlineRegion region, string why) =>
        new($"The region from instruction {region.Start} to {region.End} cannot be outlined: it {why}.");
}
