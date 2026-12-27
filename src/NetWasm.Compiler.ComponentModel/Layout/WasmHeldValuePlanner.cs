// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Finds, in each innermost loop, the places it both loads and stores at one address that it never changes, and plans a
/// local that equals each place's bytes at every point of the loop: it gets their value in front of the loop, each store
/// to the place also sets it, and each load of the place becomes a read of it.
/// </summary>
/// <remarks>
/// <para>
/// The reason. <c>c[i, j] += a[i, k] * b[k, j]</c> stores the sum on every step and loads it on the next, so each step
/// waits for the store of the last one to come back from memory. The stores stay, so memory holds what it did at every
/// moment, for another reader in the loop, a trap, a handler and the code after it.
/// </para>
/// <para>
/// The rule. Only the instructions of <see cref="WasmLoopOperations"/> may be in the loop, so nothing but its scalar
/// stores writes memory, and each of them writes the whole place or, at a known distance from it, none of its bytes
/// (<see cref="WasmStoredPlaces"/>).
/// </para>
/// <para>
/// The first value. The code that leads straight into the loop already loaded or stored the place, and nothing after
/// that may write it; or the loop's first load is the place's, which moves in front; or the place is at a fixed address that
/// the module's memory always has, as a static field is, so its load in front cannot trap; or a load in front that reads
/// memory only where the place lies in it. The last two can run where the loop would not have loaded, but it cannot trap
/// and its value is read only where the loop's own load stood. A load outside memory, which only an address the program
/// made up gives, then reads zero where it trapped, so a caller that needs the trap has no such value held.
/// </para>
/// </remarks>
public sealed class WasmHeldValuePlanner(IWasmHeldValueEntryWriter entries) : IWasmHeldValuePlanner
{
    // Each held value takes a register for the whole loop.
    private const int MaximumPerLoop = 4;
    // No memory reaches past it, so a guard's sum of the offset and the width stays a positive number of 64 bits.
    private const ulong MaximumStaticOffset = 1UL << 62;
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Try = 0x06;
    private const byte End = 0x0B;
    private const byte Delegate = 0x18;
    private const byte Drop = 0x1A;
    private const byte Select = 0x1B;
    private const byte TryTable = 0x1F;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte LocalTee = 0x22;
    private const byte GlobalGet = 0x23;
    private const byte Nop = 0x01;
    private const byte I32 = 0x7F;
    private const byte I64 = 0x7E;

    private readonly IWasmHeldValueEntryWriter _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public WasmHeldValuePlan Plan(
        byte[] coreModule, IReadOnlyList<WasmBodyInstruction> instructions, uint firstLocal, WasmLinearMemory memory, bool keepsTraps)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(memory);
        var edits = new List<WasmBodyEdit>();
        var locals = new AddedLocals(firstLocal);
        var held = 0;
        foreach (var (start, end) in InnermostLoops(instructions))
        {
            if (!Enumerable.Range(start + 1, end - start - 1).All(at => WasmLoopOperations.Contains(coreModule, instructions[at]))) continue;
            held += PlanLoop(coreModule, instructions, start, end, memory, keepsTraps, locals, edits);
        }
        return new([.. edits.OrderBy(static edit => edit.Offset)], locals.Types, held);
    }

    // The indices of each loop without a loop in it and of its end.
    private static List<(int Start, int End)> InnermostLoops(IReadOnlyList<WasmBodyInstruction> instructions)
    {
        var loops = new List<(int, int)>();
        var open = new Stack<int>();
        var lastLoop = -1;
        for (var index = 0; index < instructions.Count; index++)
        {
            switch (instructions[index].Opcode)
            {
                case Loop:
                    lastLoop = index;
                    open.Push(index);
                    break;
                case Block or If or Try or TryTable:
                    open.Push(index);
                    break;
                case End or Delegate when open.TryPop(out var start) && start == lastLoop:
                    loops.Add((start, index));
                    break;
            }
        }
        return loops;
    }

    private int PlanLoop(
        byte[] coreModule, IReadOnlyList<WasmBodyInstruction> instructions, int start, int end, WasmLinearMemory memory, bool keepsTraps,
        AddedLocals locals, List<WasmBodyEdit> edits)
    {
        var is64 = memory.Is64;
        var addresses = new WasmLoopAddresses(coreModule, WrittenLocals(coreModule, instructions, start, end));
        var lead = start;
        while (lead > 0 && WasmLoopOperations.RunsOn(coreModule, instructions[lead - 1])) lead--;
        var before = Accesses(coreModule, instructions, lead, start, is64, addresses);
        addresses.EnterLoop();
        var inside = Accesses(coreModule, instructions, start + 1, end, is64, addresses);
        var stores = inside.Where(static access => access.Memory.Stores).ToArray();
        if (stores.Length == 0) return 0;
        var places = new WasmStoredPlaces(stores, is64);
        var first = FirstLoad(instructions, start + 1, end);
        var candidates = new List<WasmLoopAccess>(MaximumPerLoop);
        var held = 0;
        locals.EnterLoop();
        foreach (var load in inside)
        {
            if (candidates.Count == MaximumPerLoop) break;
            if (load.Memory.Stores || !load.Memory.Whole || load.Memory.StaticOffset > MaximumStaticOffset ||
                candidates.Exists(load.SamePlaceAs) || !places.Owns(load)) continue;
            var address = new WasmMergeSink();
            if (!addresses.TryWrite(load.Base, address)) continue;
            candidates.Add(load);
            var known = LastKnown(before, load, is64);
            var needsNoGuard = load.Instruction == first || IsAlwaysIn(memory, load, addresses);
            if (keepsTraps && known is null && !needsNoGuard) continue;
            var value = locals.Take(load.Memory.Type);
            Enter(coreModule, instructions[start], known, load, needsNoGuard, address, value, is64, locals, edits);
            Hold(inside, load, value, edits);
            held++;
        }
        return held;
    }

    // Whether the place is at a fixed address in the bytes the memory starts with. The offset's limit keeps the sum from wrapping.
    private static bool IsAlwaysIn(WasmLinearMemory memory, WasmLoopAccess place, WasmLoopAddresses addresses) =>
        addresses.AddressOf(place.Base) is { } address && address <= memory.MinimumBytes &&
        address + place.Memory.StaticOffset + (ulong)place.Memory.Width <= memory.MinimumBytes;

    // Gives the value's local the place's value where the loop starts.
    private void Enter(
        byte[] coreModule, WasmBodyInstruction loop, WasmLoopAccess? known, WasmLoopAccess place, bool needsNoGuard,
        WasmMergeSink address, uint value, bool is64, AddedLocals locals, List<WasmBodyEdit> edits)
    {
        if (known is not null)
        {
            // A store's value is on the stack before it, a load's after it.
            edits.Add(new(known.Memory.Stores ? known.Instruction.Offset : known.Instruction.Next, 0, Local(LocalTee, value)));
            return;
        }
        var bytes = coreModule[place.Instruction.Offset..place.Instruction.Next];
        var (guard, addressLocal) = needsNoGuard ? (WasmHeldValueGuard.None, 0u)
            : is64 ? (WasmHeldValueGuard.Memory64, locals.Take(I64))
            : (WasmHeldValueGuard.Memory32, locals.Take(I32));
        edits.Add(new(loop.Offset, 0,
            _entries.Write(new(address.ToArray(), bytes, place.Memory, value, guard, addressLocal))));
    }

    // Each store to the place sets the local too, and each load of it reads the local.
    private static void Hold(List<WasmLoopAccess> inside, WasmLoopAccess place, uint value, List<WasmBodyEdit> edits)
    {
        foreach (var access in inside)
        {
            if (!access.SamePlaceAs(place)) continue;
            edits.Add(access.Memory.Stores
                ? new(access.Instruction.Offset, 0, Local(LocalTee, value))
                : new(access.Instruction.Offset, access.Instruction.Next - access.Instruction.Offset,
                    [Drop, .. Local(LocalGet, value)]));
        }
    }

    // The last access before the loop that loaded or stored the place, when no store after it may have written it.
    private static WasmLoopAccess? LastKnown(List<WasmLoopAccess> before, WasmLoopAccess place, bool is64)
    {
        for (var index = before.Count - 1; index >= 0; index--)
        {
            if (before[index].SamePlaceAs(place)) return before[index];
            if (before[index].Memory.Stores && !WasmStoredPlaces.Apart(before[index], place, is64)) return null;
        }
        return null;
    }

    // The loads and stores from first up to end, and what they address.
    private static List<WasmLoopAccess> Accesses(
        byte[] coreModule, IReadOnlyList<WasmBodyInstruction> instructions, int first, int end, bool is64, WasmLoopAddresses addresses)
    {
        var accesses = new List<WasmLoopAccess>();
        for (var index = first; index < end; index++)
        {
            var instruction = instructions[index];
            if (WasmMemoryAccessDecoder.Decode(coreModule, instruction) is { } memory)
            {
                var number = addresses.Operand(memory.Stores ? 2 : 1);
                var (root, constant) = addresses.SumOf(number);
                accesses.Add(new(instruction, memory, number, root,
                    WasmStoredPlaces.Wrapped((ulong)constant + memory.StaticOffset, is64)));
            }
            addresses.Read(instruction);
        }
        return accesses;
    }

    // The loop's first instruction that may trap, change something or not run on every entry: the load that may move in
    // front of the loop, when it is one.
    private static WasmBodyInstruction FirstLoad(IReadOnlyList<WasmBodyInstruction> instructions, int first, int end)
    {
        while (first < end && (instructions[first].Opcode is Nop or Block or Drop or Select or LocalGet or LocalSet or LocalTee or GlobalGet ||
            WasmPureNumerics.Contains(instructions[first].Opcode))) first++;
        return instructions[first];
    }

    private static HashSet<uint> WrittenLocals(byte[] coreModule, IReadOnlyList<WasmBodyInstruction> instructions, int start, int end)
    {
        var written = new HashSet<uint>();
        for (var index = start; index < end; index++)
        {
            if (instructions[index].Opcode is not (LocalSet or LocalTee)) continue;
            var at = instructions[index].Offset + 1;
            written.Add(WasmMergeRead.Unsigned(coreModule, ref at));
        }
        return written;
    }

    private static byte[] Local(byte opcode, uint local)
    {
        var code = new WasmMergeSink(8);
        code.Byte(opcode);
        code.Unsigned(local);
        return code.ToArray();
    }

    // The locals a body gains. Two loops share them: a loop gives each of its locals a value before it reads it.
    private sealed class AddedLocals(uint first)
    {
        private readonly Dictionary<byte, int> _taken = [];

        public List<byte> Types { get; } = [];

        public void EnterLoop() => _taken.Clear();

        public uint Take(byte type)
        {
            var skip = _taken.GetValueOrDefault(type);
            _taken[type] = skip + 1;
            for (var index = 0; index < Types.Count; index++)
            {
                if (Types[index] == type && skip-- == 0) return first + (uint)index;
            }
            Types.Add(type);
            return first + (uint)Types.Count - 1;
        }
    }
}
