// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A shuffle whose indices are constant, Vector128.Shuffle(v, Vector128.Create(1, 0, 3, 2)) as written or as inlining
// leaves it (a sorting network's Exchange(v, Create(...), ...)), becomes one ShuffleConstant holding its byte lanes,
// which emission writes as Wasm's i8x16.shuffle. The general shuffle builds its indices lane by lane, clamps them,
// scales them to bytes and swizzles; Binaryen folds that to a swizzle by a constant, which Wasmtime runs as two constant
// loads, a saturating add and a pshufb on x64, where the immediate shuffle is one pshufd for a lane permutation.
//
// The indices are a constant vector (LoadVector128, which ConstantVectorRewriter makes of a Create of constants) right
// before the call, or a load of a local whose latest store took one, as an inlined helper's parameter does (the inliner
// stores the arguments last first, so the other arguments' values may sit between the constant and its store); the
// local is never address-taken, and no branch or protected region enters between the constant and the call. An index
// past the last lane reads zero, as Shuffle defines; so does one of ShuffleNative, which may read anything there.
// Indices of native-sized integers keep the call: their lane size is the target's.
internal sealed class ConstantShuffleRewriter(
    ICalledMethodResolver calledMethods,
    IRuntimeIntrinsicRegistry intrinsics,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Proofs name instructions by offset, which the rewrite renumbers; they are made after it.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null || body.ArrayStoreProof is not null)
        {
            return body;
        }
        var instructions = body.Instructions;
        List<(int Index, int LaneSize)>? shuffles = null;
        for (var index = 1; index < instructions.Length; index++)
        {
            if (Shuffle(instructions[index]) is { } laneSize) (shuffles ??= []).Add((index, laneSize));
        }
        if (shuffles is null)
        {
            return body;
        }
        var site = new Site(body, InstructionEntries.Of(body), new int[instructions.Length], []);
        foreach (var instruction in instructions)
        {
            if (instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index address })
            {
                site.Addressed.Add(address.Value);
            }
        }
        var stores = new Dictionary<int, int>();
        List<CilInstruction>[]? replacements = null;
        var next = 0;
        // The straight-line run each instruction is in: a new one starts wherever control can enter other than by
        // falling in. Two instructions in one run see the same values from each other.
        for (int index = 0, run = 0; index < instructions.Length && next < shuffles.Count; index++)
        {
            if (site.Entries.Contains(instructions[index].Offset)) run++;
            site.Runs[index] = run;
            if (instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored })
            {
                stores[stored.Value] = index;
            }
            if (shuffles[next].Index != index)
            {
                continue;
            }
            var laneSize = shuffles[next++].LaneSize;
            if (Indices(site, index, stores) is not { } indices)
            {
                continue;
            }
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            replacements[index - 1].Clear();
            replacements[index] = [instructions[index] with
            {
                Operation = CilOperation.ShuffleConstant,
                Operand = Lanes(indices, laneSize),
            }];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    // The lane size in bytes of a Shuffle or ShuffleNative of 16-byte vectors whose indices have a fixed size.
    private int? Shuffle(CilInstruction instruction) =>
        ConstantVectorLanes.Intrinsic(instruction, _calledMethods, _intrinsics) is ({ } method, RuntimeIntrinsic.SimdShuffle) &&
        method.Signature.ParameterSignatureTypes is [_, var indices]
            ? ConstantVectorLanes.Size(indices)
            : null;

    // The constant indices of the shuffle at index, from the instruction right before it, which the rewrite removes: a
    // constant vector, or the load of a local whose latest store took one. Nothing enters the run from the constant to
    // the shuffle, so each path to the shuffle passes them.
    private CilOperand.VectorBytes? Indices(Site site, int index, Dictionary<int, int> stores)
    {
        var instructions = site.Body.Instructions;
        int producer;
        if (instructions[index - 1].Operation == CilOperation.LoadVector128)
        {
            producer = index - 1;
        }
        else if (instructions[index - 1] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index loaded } &&
            !site.Addressed.Contains(loaded.Value) &&
            stores.TryGetValue(loaded.Value, out var store) &&
            site.Producer(store, _graphs, _stacks) is { } stored)
        {
            producer = stored;
        }
        else
        {
            return null;
        }
        return instructions[producer] is { Operation: CilOperation.LoadVector128, Operand: CilOperand.VectorBytes indices } &&
            site.Runs[producer] == site.Runs[index]
                ? indices
                : null;
    }

    // Byte lane b of lane j reads byte index * size + b % size of the vector, or zero (16) when the index, as an
    // unsigned number of the lane's width, is past the last lane.
    private static CilOperand.VectorBytes Lanes(CilOperand.VectorBytes indices, int laneSize)
    {
        var lanes = 16 / laneSize;
        long low = 0, high = 0;
        for (var lane = 0; lane < 16; lane++)
        {
            var first = lane / laneSize * laneSize;
            ulong index = 0;
            for (var part = laneSize - 1; part >= 0; part--)
            {
                index = index << 8 | indices[first + part];
            }
            var source = index < (ulong)lanes ? (long)index * laneSize + lane % laneSize : 16;
            if (lane < 8) low |= source << (lane * 8);
            else high |= source << ((lane - 8) * 8);
        }
        return new(low, high);
    }

    // One body's facts: where control enters, the run each instruction is in, the locals whose address is taken, and,
    // once a stored value's producer is not right before its store, the producers of stack values, from entry stacks
    // only such a body pays for.
    private sealed record Site(CilMethodBody Body, HashSet<int> Entries, int[] Runs, HashSet<int> Addressed)
    {
        private StackSlotProducers? _producers;

        // The instruction that pushed the value a store takes.
        public int? Producer(int store, IControlFlowGraphBuilder graphs, ITypedStackValidator stacks)
        {
            if (Body.Instructions[store - 1].Operation == CilOperation.LoadVector128)
            {
                return store - 1;
            }
            _producers ??= new StackSlotProducers(Body, stacks.Validate(graphs.Build(Body)).InstructionEntryStacks);
            return _producers.FindTop(store);
        }
    }
}
