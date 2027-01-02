// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Outlining;

// Selects each runtime-async suspension path. A path starts at a call to the core library's RuntimeAsync.SuspendPath,
// which the lowering (RuntimeAsyncBodyBuilder) writes first on an await's not-completed path when the await is outside
// the body's loops. It ends where the path leaves its function: the return of the suspension exit the path carries or,
// in a body inlined into a caller, that return's branch to the caller's continuation. A leave from a protected block
// is written as a conditional branch on the leave's target, which the block's end then follows, so such a path ends at
// the last instruction of its block and falls into the end. The path runs only when an await suspends, so moving it
// out takes its code, its locals and its registers out of the function the completed path runs in.
//
// Only a path that leaves its function and nowhere else moves (a Tail region): it returns, tail-calls or throws, or
// falls into the function's end, and no branch in it names a construct of the function. Any other path stays, with only
// its marker dropped (Kept). A path that branches to its function's code or falls into its block's end would make its
// function give back the locals the body reads on and the way it took, for the body to read after the call: a call
// that takes and returns that many values keeps them all live around it, and the engine's register allocator, which
// knows no branch weights, then spills on the completed path, the one the move was to lighten. A path that leaves its
// function gives back only what its function returns.
//
// No handler around a path reads what the path writes (WasmOutlineRegion.HandlersIgnoreRegionWrites). The lowering
// sets the method's suspending local before the marker, and nothing on the path clears it, so an exception from the
// path reaches a handler of the method only while it is set:
// - a user handler around an await tests the local first and leaves at once: a catch rethrows, a filter declines, a
//   finally or fault ends;
// - the method's own catch, and its entry's, read only locals written when the method starts or at the catch's entry;
// - after that catch, nothing in the activation runs again.
//
// A path inlined into a caller can run on into that caller's own suspension path, where the callee always suspends and nothing
// jumps over its path. It leaves its function only by the other path, so it stays, and the other is a path of its own.
//
// A path that holds nothing past its marker is a compiler defect: the lowering writes none.
internal sealed class SuspendPathRegionSelector : IWasmOutlineRegionSelector
{
    private const byte Unreachable = 0x00;
    private const byte Throw = 0x08;
    private const byte ThrowRef = 0x0a;
    private const byte Branch = 0x0c;
    private const byte BranchIf = 0x0d;
    private const byte BranchTable = 0x0e;
    private const byte Return = 0x0f;
    private const byte Call = 0x10;
    private const byte ReturnCall = 0x12;
    private const byte ReturnCallIndirect = 0x13;
    private const byte TryTable = 0x1f;
    private const byte BranchOnNull = 0xd5;
    private const byte BranchOnNonNull = 0xd6;

    private readonly uint _marker;
    private readonly byte[] _markerCall;
    private readonly bool _movesUnprotectedPaths;

    // markerFunctionIndex: RuntimeAsync.SuspendPath's function index, imports counted; markerCall: the bytes of a call of
    // it. movesUnprotectedPaths: whether a path that no try_table encloses moves too, or stays with only its marker
    // dropped. A path inside a try_table (an await in a try) leaves its function's handler code; one outside (a leaf
    // await, such as CallCost's EmptyAsync) is moved for its code and registers alone.
    public SuspendPathRegionSelector(uint markerFunctionIndex, byte[] markerCall, bool movesUnprotectedPaths = true)
    {
        ArgumentNullException.ThrowIfNull(markerCall);
        _marker = markerFunctionIndex;
        _markerCall = markerCall;
        _movesUnprotectedPaths = movesUnprotectedPaths;
    }

    public ImmutableArray<WasmOutlineRegion> Select(WasmBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // A body that doesn't call the marker holds no path, and is never decoded.
        if (body.Bytes.AsSpan().IndexOf(_markerCall) < 0)
            return [];
        var instructions = body.Instructions;
        var regions = ImmutableArray.CreateBuilder<WasmOutlineRegion>();
        var labels = new List<uint>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (!IsMarker(body, index))
                continue;
            var end = PathEnd(body, index);
            regions.Add(!IsMarker(body, end + 1) && (_movesUnprotectedPaths || IsProtected(instructions, index)) &&
                    LeavesOnlyItsFunction(body, index, end, labels)
                ? new WasmOutlineRegion(index, end, WasmOutlineRegionKind.Tail, DropLeading: 1,
                    HandlersIgnoreRegionWrites: true)
                : new WasmOutlineRegion(index, index, WasmOutlineRegionKind.Kept, DropLeading: 1,
                    HandlersIgnoreRegionWrites: false));
            index = end;
        }
        return regions.ToImmutable();
    }

    private bool IsMarker(WasmBody body, int index) =>
        body.Instructions[index] is { Opcode: Call, Index: var callee } && callee == _marker;

    // The last instruction before another marker; or the first instruction at the marker's depth that doesn't fall through or, before one, the last instruction of the
    // marker's block: the one before the else or end of the construct around the marker (shallower than it), or before
    // the body's last end. Constructs the path opens close inside it.
    private int PathEnd(WasmBody body, int marker)
    {
        var instructions = body.Instructions;
        var depth = instructions[marker].Depth;
        // The body's last end stops the walk, so it never runs past the body.
        for (var index = marker + 1; ; index++)
        {
            var instruction = instructions[index];
            if (instruction.Depth < depth || index == instructions.Length - 1 || IsMarker(body, index))
            {
                if (index - 1 == marker)
                {
                    throw new InvalidOperationException(
                        $"The suspension path at instruction {marker} holds nothing past its marker.");
                }
                return index - 1;
            }
            if (instruction.Depth == depth && instruction.Opcode is Return or Branch or BranchTable or Unreachable or
                    Throw or ThrowRef or ReturnCall or ReturnCallIndirect)
            {
                return index;
            }
        }
    }

    // Whether the path from the marker to end leaves its function and nowhere else: its last instruction doesn't fall
    // through, or falls into the function's end, and no branch in it names a construct around the marker (the
    // function's own block, label -1, is a return). A try_table in the path that catches into a construct around it is
    // left for the outliner to fail.
    private static bool LeavesOnlyItsFunction(WasmBody body, int marker, int end, List<uint> labels)
    {
        var instructions = body.Instructions;
        var fallsThrough = instructions[end].Opcode is not (Return or Branch or BranchTable or Unreachable or Throw or
            ThrowRef or ReturnCall or ReturnCallIndirect);
        if (fallsThrough && end + 1 != instructions.Length - 1)
            return false;
        var depth = instructions[marker].Depth;
        for (var index = marker + 1; index <= end; index++)
        {
            var instruction = instructions[index];
            if (instruction.Opcode is not (Branch or BranchIf or BranchTable or BranchOnNull or BranchOnNonNull))
                continue;
            labels.Clear();
            WasmBranchLabels.Read(body.Bytes, instruction.Offset, labels);
            foreach (var label in labels)
            {
                var target = instruction.Depth - 1 - (int)label;
                if (target >= 0 && target < depth)
                    return false;
            }
        }
        return true;
    }

    // Whether a try_table encloses the instruction.
    private static bool IsProtected(ImmutableArray<WasmBodyInstruction> instructions, int index)
    {
        for (var opener = instructions[index].Enclosing; opener >= 0; opener = instructions[opener].Enclosing)
        {
            if (instructions[opener].Opcode == TryTable)
                return true;
        }
        return false;
    }
}
