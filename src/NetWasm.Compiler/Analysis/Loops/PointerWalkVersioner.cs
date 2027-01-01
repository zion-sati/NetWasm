// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A walk that moves a reference on by a constant each time a separate counter counts down, as
// `for (int i = n; i >= 0; --i) { use(p, Unsafe.Add(ref p, 1)); p = ref Unsafe.Add(ref p, 2); }`, checks each element's
// address for 0 on every iteration: neither the indexed-read versioner (whose reference the loop does not write) nor
// the walk unroller (whose count is the walk's own) covers it. A loop entered at its condition `i >= 0`, whose counter
// i (an int local nothing takes the address of) it writes once as `i = i - 1` just before the condition, whose body
// does not branch, and which writes a reference p once as `p = ref Unsafe.Add(ref p, s)` with s > 0 after reading
// through it, runs i0 + 1 times for a counter i0 on entry, so its reads of p and of Unsafe.Add(ref p, k), 0 <= k <=
// kmax, lie between p's elements 0 and s * i0 + kmax. Ahead of the loop a test of that run (NonZeroAddressRange, with
// i0 not negative and s * i0 + kmax within int) picks a copy of the loop whose reads NonZeroAddress marks; where it
// fails the loop runs as it was and throws where O0 does. The copy keeps the loop's locals, so the code after it sees
// what the loop leaves. Each read loads the element type the walk steps by, so a read covers no byte past the run.
// Methods with protected regions are left alone, as the null-check proof leaves them.
internal sealed class PointerWalkVersioner(
    IRuntimeIntrinsicRegistry intrinsics,
    IVectorLoopMethodResolver methods,
    ITypeRepository types,
    IFieldRepository fields,
    bool enabled) : IByRefLoopVersioner
{
    // The deepest the tests stack values.
    private const int TestStack = 6;

    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    // A counted walk: the loop's head, condition and back edge, its counter and reference, the step s in elements,
    // the element type, the greatest offset read, and the instructions whose result is a read's address.
    private sealed record Walk(
        int Head, int Condition, int Back, int Counter, int Reference, int Step, CliTypeIdentity Element, int Furthest,
        HashSet<int> Addresses);

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!enabled || !body.ExceptionRegions.IsEmpty ||
            !instructions.Any(instruction => Intrinsic(instruction) == RuntimeIntrinsic.UnsafeAdd))
        {
            return body;
        }
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var targets = instructions
            .Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>()
            .Select(target => indices[target.Offset])
            .ToHashSet();
        var addressed = instructions
            .Where(static instruction => instruction.Operation == CilOperation.LoadLocalAddress)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value)
            .ToHashSet();
        var emitted = LoopCopyCost.EmittedBefore(instructions);
        var walks = new List<Walk>();
        for (var back = 4; back < instructions.Length; back++)
        {
            if (Match(body, indices, targets, addressed, emitted, back) is { } walk) walks.Add(walk);
        }
        if (walks.Count == 0) return body;

        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var walk in walks) replacements[walk.Head - 1] = Versioned(instructions, walk, indices);
        return RenumberedInstructions.Splice(body, replacements) with { MaxStack = body.MaxStack + TestStack };
    }

    private Walk? Match(
        CilMethodBody body, Dictionary<int, int> indices, HashSet<int> targets, HashSet<int> addressed, int[] emitted, int back)
    {
        var instructions = body.Instructions;
        // `br condition; head: body; i = i - 1; condition: ldloc i; ldc.i4.0; bge head`.
        if (instructions[back] is not { Operation: CilOperation.BranchIfGreaterThanOrEqualSigned, Operand: CilOperand.BranchTarget { Offset: var headOffset } } ||
            indices[headOffset] is not (> 0 and var head) || head >= back - 6 ||
            instructions[head - 1] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var conditionOffset } } ||
            indices[conditionOffset] != back - 2 ||
            emitted[back + 1] - emitted[head] > ArrayLoopVersioner.LoopInstructionBudget ||
            instructions[back - 2] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } } ||
            instructions[back - 1] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 0 } } ||
            body.Locals[counter] != CliValueKind.I4 || addressed.Contains(counter) ||
            !IsDecrement(instructions, back - 6, counter))
        {
            return null;
        }
        var condition = back - 2;
        // Straight-line: no branch in the body, and nothing but the jump and the back edge branches into the loop.
        for (var index = head; index < condition; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget ||
                instructions[index].Operation is CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or
                    CilOperation.EndFinally or CilOperation.EndFilter ||
                (index > head && targets.Contains(index)))
            {
                return null;
            }
        }
        // The reference's one update, `p = ref Unsafe.Add(ref p, s)`: the only store to p in the loop, and no store
        // to the counter but its decrement.
        var stores = Enumerable.Range(head, condition - head)
            .Where(index => instructions[index].Operation == CilOperation.StoreLocal)
            .ToList();
        var counterStores = stores.Count(index => ((CilOperand.Index)instructions[index].Operand).Value == counter);
        if (counterStores != 1) return null;
        foreach (var update in stores)
        {
            var reference = ((CilOperand.Index)instructions[update].Operand).Value;
            if (reference == counter || update < head + 3 ||
                body.LocalSignatureTypes[reference].Shape != CliTypeShape.ManagedByReference || addressed.Contains(reference) ||
                stores.Count(index => ((CilOperand.Index)instructions[index].Operand).Value == reference) != 1 ||
                instructions[update - 3] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var source } } ||
                source != reference ||
                instructions[update - 2] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > 0 and var step } } ||
                UnsafeAdd(instructions[update - 1]) is not { } advance ||
                advance.Signature.ParameterTypes[1] != CliValueKind.I4)
            {
                continue;
            }
            var element = advance.MethodArguments[0];
            if (Reads(body, head, update - 3, condition, reference, element) is not { } reads || reads.Count == 0) continue;
            var furthest = reads.Max(static read => read.Offset);
            return new Walk(head, condition, back, counter, reference, step, element, furthest,
                [.. reads.Select(static read => read.Address)]);
        }
        return null;
    }

    // `ldloc i; ldc.i4.1; sub; stloc i` at start.
    private static bool IsDecrement(ImmutableArray<CilInstruction> instructions, int start, int counter) =>
        start >= 0 &&
        instructions[start] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } } && loaded == counter &&
        instructions[start + 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 1 } } &&
        instructions[start + 2].Operation == CilOperation.Subtract &&
        instructions[start + 3] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } && stored == counter;

    // Every use of the reference in the loop but its update: `ldloc p; ldobj T` (offset 0) or `ldloc p; ldc.i4 k;
    // call Unsafe.Add<T>(ref T, int); ldobj T` with k >= 0, or a field of T loaded there, before the update. Null when
    // any use is something else.
    private List<(int Address, int Offset)>? Reads(
        CilMethodBody body, int head, int updateStart, int condition, int reference, CliTypeIdentity element)
    {
        var instructions = body.Instructions;
        var reads = new List<(int Address, int Offset)>();
        for (var index = head; index < condition; index++)
        {
            if (index == updateStart) continue;
            if (instructions[index] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } ||
                local != reference)
            {
                continue;
            }
            if (index > updateStart) return null;
            // Earlier rewrites leave nops between an address and its load. The update's four instructions follow a read,
            // so its address and load lie before the update ends.
            int Next(int at)
            {
                while (instructions[at].Operation == CilOperation.Nop) at++;
                return at;
            }
            var next = Next(index + 1);
            if (Loads(instructions[next], element))
            {
                reads.Add((index, 0));
                continue;
            }
            var call = Next(next + 1);
            var load = Next(call + 1);
            if (instructions[next] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= 0 and var offset } } &&
                UnsafeAdd(instructions[call]) is { } add &&
                add.Signature.ParameterTypes[1] == CliValueKind.I4 &&
                add.MethodArguments[0].Equals(element) &&
                Loads(instructions[load], element))
            {
                reads.Add((call, offset));
                continue;
            }
            return null;
        }
        return reads;
    }

    // A load of the element, or of one of its own instance fields, which lies within it. IL names a field of a type that is
    // not generic by its definition alone.
    private bool Loads(CilInstruction instruction, CliTypeIdentity element) => instruction switch
    {
        { Operation: CilOperation.LoadObject, Operand: CilOperand.TypeIdentity { Value: var type } } => type.Equals(element),
        { Operation: CilOperation.LoadField, Operand: CilOperand.FieldInstance { Value: var field } } =>
            !field.Definition.IsStatic && field.DeclaringType.Equals(element),
        { Operation: CilOperation.LoadField, Operand: CilOperand.Entity { Key: var key } } =>
            _fields.GetField(key) is { IsStatic: false } field && CliTypeIdentity.FromDefinition(_types.GetTypeDefinition(field.DeclaringType)).Equals(element),
        _ => false,
    };

    // In place of the jump into the loop: the tests, a jump to the copy's condition, the copy, a jump past the loop,
    // and the original jump, where a failed test lands.
    private List<CilInstruction> Versioned(ImmutableArray<CilInstruction> instructions, Walk walk, Dictionary<int, int> indices)
    {
        var list = new List<CilInstruction>();
        var failure = new CilOperand.BranchTarget(int.MinValue);
        void Add(CilOperation operation, CilOperand? operand) => list.Add(new CilInstruction(0, 1, operation, operand ?? new CilOperand.None()));
        void Counter() => Add(CilOperation.LoadLocal, new CilOperand.Index(walk.Counter));

        // A negative counter runs no iteration: the loop runs as it was.
        Counter();
        Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
        Add(CilOperation.BranchIfLessThanSigned, failure);
        // s * i0 + kmax within int.
        Counter();
        Add(CilOperation.LoadInt32, new CilOperand.ConstantI4((int.MaxValue - walk.Furthest) / walk.Step));
        Add(CilOperation.BranchIfGreaterThanSigned, failure);
        NonZeroAddressRange.BranchUnlessNonZero(
            Add,
            () => Add(CilOperation.LoadLocal, new CilOperand.Index(walk.Reference)),
            () =>
            {
                Counter();
                Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(walk.Step));
                Add(CilOperation.Multiply, null);
                Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(walk.Furthest));
                Add(CilOperation.Add, null);
            },
            walk.Element,
            failure);

        // The copy, each read's address marked; branches within the loop go to the copy.
        var nonZero = new CilOperand.MethodInstance(_methods.Resolve(VectorLoopMethod.NonZeroAddress, walk.Element));
        var positions = new Dictionary<int, int>();
        var copyStart = list.Count + 1;
        var position = copyStart;
        for (var index = walk.Head; index <= walk.Back; index++)
        {
            positions[index] = position;
            position += walk.Addresses.Contains(index) ? 2 : 1;
        }
        Add(CilOperation.Branch, RenumberedInstructions.Local(positions[walk.Condition]));
        for (var index = walk.Head; index <= walk.Back; index++)
        {
            var instruction = instructions[index];
            var operand = instruction.Operand is CilOperand.BranchTarget { Offset: var target } &&
                indices[target] is var destination && destination >= walk.Head && destination <= walk.Back
                ? RenumberedInstructions.Local(positions[destination])
                : instruction.Operand;
            // Each copied instruction reports its own line, not that of the entry branch the copy is spliced in for.
            list.Add(new CilInstruction(0, 1, instruction.Operation, operand)
            {
                SequencePointOffset = instruction.LineOffset,
                CallSite = instruction.CallSite,
                InlinedFrom = instruction.InlinedFrom,
                Suspends = instruction.Suspends,
            });
            if (walk.Addresses.Contains(index)) Add(CilOperation.Call, nonZero);
        }
        Add(CilOperation.Branch, new CilOperand.BranchTarget(instructions[walk.Back].NextOffset));
        var original = list.Count;
        list.Add(instructions[walk.Head - 1]);
        for (var index = 0; index < copyStart; index++)
        {
            if (list[index].Operand == failure) list[index] = list[index] with { Operand = RenumberedInstructions.Local(original) };
        }
        return list;
    }

    private RuntimeIntrinsic? Intrinsic(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } &&
        _intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic)
            ? intrinsic
            : null;

    // The Unsafe.Add<T> an instruction calls, if it calls one.
    private MethodInstanceModel? UnsafeAdd(CilInstruction instruction) =>
        Intrinsic(instruction) == RuntimeIntrinsic.UnsafeAdd ? ((CilOperand.MethodInstance)instruction.Operand).Value : null;
}
