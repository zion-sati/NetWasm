// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An element access at `i + k` computes base + 16 + (i + k) * size each time; x64 folds that into one address, but
// arm64 spends a shifted add on each. In an innermost loop that cannot start a collection (ICountedLoopFinder), with an
// int counter i written once as `i = i + c`, each proven access to a 2-, 4- or 8-byte primitive element of an array
// the loop does not write (IArrayElementAccessFinder) instead reads a reference p kept for that array: the loop's entry
// sets p to the element one step before i's, p moves one step at the loop's head, and an access at `i + k` reads p
// plus k elements. That is the element the access would read when each trip runs the update once, after every access,
// and entering the loop skips both the head and the update or neither (IHeadAdvanceProver); moving at the head lets
// x64 use the 32-bit add's result with no zero-extension. Taking the array's data reference first throws on a null
// array where the loop might not have touched it, so each one counts as unproven unless the loop, entered at its
// condition, reads that array's length there first (IEntryLengthReadProver); the accesses of a skipped one stay as they
// are. The bounds proof covered each access, so its address is not 0. One counter per loop; loops whose rewrites would touch the same instructions keep the first;
// methods with protected regions are left alone. p may point one step outside its array before the loop, where no
// collection can see it.
internal sealed class ArrayAddressInductionWriter(
    IMethodBranchLayoutReader layouts,
    IAddressTakenVariableFinder addressedVariables,
    ICountedLoopFinder loops,
    IArrayElementAccessFinder accesses,
    IHeadAdvanceProver headAdvance,
    IEntryLengthReadProver lengthReads,
    IVectorLoopMethodResolver methods) : IArrayAddressInductionWriter
{
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IAddressTakenVariableFinder _addressedVariables = addressedVariables ??
        throw new ArgumentNullException(nameof(addressedVariables));
    private readonly ICountedLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IArrayElementAccessFinder _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IHeadAdvanceProver _headAdvance = headAdvance ?? throw new ArgumentNullException(nameof(headAdvance));
    private readonly IEntryLengthReadProver _lengthReads = lengthReads ?? throw new ArgumentNullException(nameof(lengthReads));
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ArrayAddressInduction? Write(CilMethodBody body, ImmutableHashSet<int> skipped)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(skipped);
        var instructions = body.Instructions;
        if (!body.ExceptionRegions.IsEmpty || body.ArrayBoundsProof is not { } proof ||
            !proof.Describes(instructions, body.Locals, body.LocalSignatureTypes))
        {
            return null;
        }
        var layout = _layouts.Read(body);
        var addressed = _addressedVariables.Find(instructions);
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[]? replacements = null;
        // The instructions earlier loops' rewrites replace.
        var claimed = new HashSet<int>();
        // Each unproven data reference: the instruction whose replacement holds it, its place there, and its first access.
        var unproven = new List<(int Index, int Place, int Access)>();
        foreach (var counted in _loops.Find(body, layout, addressed))
        {
            var loop = counted.Loop;
            foreach (var counter in counted.Counters)
            {
                if (body.Locals[counter.Local] != CliValueKind.I4) continue;
                var found = WithoutSkipped(_accesses.Find(body, proof, layout, loop.Head, loop.Back, counter.Local, addressed), skipped);
                if (found.IsEmpty || !_headAdvance.Proves(layout, loop, counter, found)) continue;
                int[] replaced =
                [
                    .. found.SelectMany(static access => Enumerable.Range(access.Array, access.IndexEnd - access.Array + 1).Append(access.Operation)),
                    loop.Head - 1, loop.Head, .. loop.Redirects,
                ];
                if (replaced.Any(claimed.Contains)) break;
                claimed.UnionWith(replaced);
                replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
                var prologue = new List<CilInstruction>();
                var advance = new List<CilInstruction>();
                var unprovenPlaces = new List<(int Place, int Access)>();
                foreach (var group in found.GroupBy(ReferenceOf))
                {
                    var element = group.First().Element;
                    var add = Call(_methods.Resolve(VectorLoopMethod.UnsafeAddInt32, element));
                    // The bounds proof puts each access's index inside the array, so its address is not 0.
                    var nonZero = Call(_methods.Resolve(VectorLoopMethod.NonZeroAddress, element));
                    var type = CliTypeIdentity.ManagedByReference(element);
                    locals.Add(type.StackKind);
                    localTypes.Add(type);
                    var reference = locals.Count - 1;
                    if (loop.Entry == loop.Head || !_lengthReads.Proves(instructions, loop.Entry, loop.Back, group.Key.Variable))
                    {
                        unprovenPlaces.Add((prologue.Count + 1, group.First().Array));
                    }
                    prologue.AddRange(
                    [
                        Instruction(instructions[group.First().Array].Operation, instructions[group.First().Array].Operand),
                        Call(_methods.Resolve(VectorLoopMethod.ArrayData, element)),
                        Instruction(CilOperation.LoadLocal, new CilOperand.Index(counter.Local)),
                        add,
                        Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(-counter.Step)),
                        add,
                        Instruction(CilOperation.StoreLocal, new CilOperand.Index(reference)),
                    ]);
                    advance.AddRange(
                    [
                        Instruction(CilOperation.LoadLocal, new CilOperand.Index(reference)),
                        Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(counter.Step)),
                        add,
                        Instruction(CilOperation.StoreLocal, new CilOperand.Index(reference)),
                    ]);
                    foreach (var access in group)
                    {
                        replacements[access.Array] = access.Offset == 0
                            ? [Instruction(CilOperation.LoadLocal, new CilOperand.Index(reference)), nonZero]
                            :
                            [
                                Instruction(CilOperation.LoadLocal, new CilOperand.Index(reference)),
                                Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(access.Offset)), add, nonZero,
                            ];
                        // Nops between the array's load and the index keep their place.
                        for (var index = access.IndexStart; index <= access.IndexEnd; index++) replacements[index] = [];
                        replacements[access.Operation] = access.Kind switch
                        {
                            ArrayElementAccessKind.Load => [Instruction(CilOperation.LoadObject, new CilOperand.TypeIdentity(element))],
                            ArrayElementAccessKind.Store => [Instruction(CilOperation.StoreObject, new CilOperand.TypeIdentity(element))],
                            _ => [],
                        };
                    }
                }
                // Entered at its head, the loop falls in from the instruction before it, after which the entry goes; entered
                // at its condition, it is the jump there, before which the entry goes, and other jumps to the condition from
                // outside now jump to the entry.
                var before = instructions[loop.Head - 1];
                var first = loop.Entry == loop.Head ? 1 : 0;
                replacements[loop.Head - 1] = loop.Entry == loop.Head ? [before, .. prologue] : [.. prologue, before];
                unproven.AddRange(unprovenPlaces.Select(unprovenPlace => (loop.Head - 1, first + unprovenPlace.Place, unprovenPlace.Access)));
                replacements[loop.Head] = [.. advance, .. replacements[loop.Head]];
                foreach (var redirect in loop.Redirects)
                {
                    replacements[redirect] = [Instruction(instructions[redirect].Operation, new CilOperand.BranchTarget(before.Offset))];
                }
                break;
            }
        }
        if (replacements is null) return null;
        // A spliced instruction's offset is its place in the new list.
        var starts = new int[replacements.Length];
        for (var index = 1; index < replacements.Length; index++) starts[index] = starts[index - 1] + replacements[index - 1].Count;
        var rewritten = RenumberedInstructions.Splice(body, replacements) with
        {
            MaxStack = body.MaxStack + 3,
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = localTypes.ToImmutable(),
            ArrayBoundsProof = null,
        };
        return new(rewritten, [.. unproven.Select(place => new UnprovenDataReference(starts[place.Index] + place.Place, place.Access))]);
    }

    // Accesses with the same key read through one reference.
    private static ((bool Argument, int Index) Variable, string Element) ReferenceOf(ArrayElementAccess access) =>
        (access.Variable, access.Element.CanonicalName);

    private static ImmutableArray<ArrayElementAccess> WithoutSkipped(ImmutableArray<ArrayElementAccess> accesses, ImmutableHashSet<int> skipped)
    {
        var references = accesses.Where(access => skipped.Contains(access.Array)).Select(ReferenceOf).ToHashSet();
        return [.. accesses.Where(access => !references.Contains(ReferenceOf(access)))];
    }

    private static CilInstruction Call(MethodInstanceModel method) => Instruction(CilOperation.Call, new CilOperand.MethodInstance(method));

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
