// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IAddressInductionRewriter
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// Upstream's vector loops read `Unsafe.Add(ref first, (nint)i)` with `i += 8`,
// as do span indexers inlined into a counted loop, so every load waits on the
// counter, its scaling and an add (SequenceCompareTo's char loop: 350 ns for
// 3,000 chars against 225 with references that advance on their own). In an
// innermost loop whose counter i, a local of int or native int, it writes only
// as `i = i + c` or `i - c` with a constant c, each Unsafe.Add of i to a
// reference the loop does not write, a local or argument nothing takes the
// address of, gets a reference local p: the loop's entry sets p to that
// address, its reads of it read p (and of `i + k`, Unsafe.Add of p and k), and
// p moves c elements just before i moves c, so p equals the address everywhere
// the loop reads it. Elements wider than a byte save the counter's scaling; a
// byte's address costs the add p's advance does, so byte reads stay. An int counter
// passed as a native int sign-extends into p; a read that zero-extends it
// (upstream's span indexer passes `(nint)(uint)index`) reads the same address
// wherever the address lies within its object, where a negative int would
// lie 4 GiB on. The loop is entered at its head, which the instruction before
// falls into, or at its condition, which a jump just before the head reaches and
// other jumps from outside then reach through it; it allocates nothing and calls
// nothing but Unsafe and Vector128 intrinsics, except on its way to a throw,
// so no collection can see p, which may end up past its object's end; methods
// with protected regions are left alone.
internal sealed class AddressInductionRewriter(
    ICalledMethodResolver calledMethods,
    IRuntimeIntrinsicRegistry intrinsics,
    IMethodBranchLayoutReader layouts,
    IAddressTakenVariableFinder addressedVariables,
    ICountedLoopFinder loops,
    bool enabled) : IAddressInductionRewriter
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IAddressTakenVariableFinder _addressedVariables = addressedVariables ??
        throw new ArgumentNullException(nameof(addressedVariables));
    private readonly ICountedLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));

    // A read of base plus the counter and Offset: Base loads the reference and
    // Add is the call; the instructions between compute the index.
    private sealed record Read(int Base, int Add, int Offset);

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!enabled || !body.ExceptionRegions.IsEmpty ||
            !instructions.Any(instruction => Intrinsic(instruction) == RuntimeIntrinsic.UnsafeAdd))
        {
            return body;
        }
        var layout = _layouts.Read(body);
        var addressed = _addressedVariables.Find(instructions);
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[]? replacements = null;
        // The instructions earlier loops' rewrites replace.
        var claimed = new HashSet<int>();
        foreach (var counted in _loops.Find(body, layout, addressed))
        {
            var (head, back, entry, redirects) = counted.Loop;
            foreach (var increment in counted.Counters)
            {
                var reads = Reads(body, layout, head, back, increment.Local, addressed);
                if (reads.Count == 0) continue;
                // A jump to an earlier loop's condition can be the instruction that falls into this one.
                int[] replaced =
                [
                    .. reads.SelectMany(static read => Enumerable.Range(read.Base, read.Add - read.Base + 1)),
                    head - 1, increment.Load, .. redirects,
                ];
                if (replaced.Any(claimed.Contains)) break;
                claimed.UnionWith(replaced);
                replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
                var prologue = new List<CilInstruction>();
                var advance = new List<CilInstruction>();
                // One reference per base, element type and offset kind.
                foreach (var group in reads.GroupBy(read => (
                    Key(instructions[read.Base]),
                    Method(instructions[read.Add]).MethodArguments[0],
                    Method(instructions[read.Add]).Signature.ParameterTypes[1])))
                {
                    var first = group.First();
                    var add = instructions[first.Add];
                    var method = Method(add);
                    var native = method.Signature.ParameterTypes[1] == CliValueKind.NativeInt;
                    var widen = native && body.Locals[increment.Local] == CliValueKind.I4;
                    var type = CliTypeIdentity.ManagedByReference(method.MethodArguments[0]);
                    locals.Add(type.StackKind);
                    localTypes.Add(type);
                    var reference = locals.Count - 1;
                    prologue.Add(Copy(instructions[first.Base]));
                    prologue.Add(Instruction(CilOperation.LoadLocal, new CilOperand.Index(increment.Local)));
                    if (widen) prologue.Add(Instruction(CilOperation.ConvertNativeInt, new CilOperand.None()));
                    prologue.Add(Copy(add));
                    prologue.Add(Instruction(CilOperation.StoreLocal, new CilOperand.Index(reference)));
                    advance.Add(Instruction(CilOperation.LoadLocal, new CilOperand.Index(reference)));
                    advance.Add(Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(increment.Step)));
                    if (native) advance.Add(Instruction(CilOperation.ConvertNativeInt, new CilOperand.None()));
                    advance.Add(Copy(add));
                    advance.Add(Instruction(CilOperation.StoreLocal, new CilOperand.Index(reference)));
                    foreach (var read in group)
                    {
                        replacements[read.Base] = [Instruction(CilOperation.LoadLocal, new CilOperand.Index(reference))];
                        for (var index = read.Base + 1; index < read.Add; index++) replacements[index] = [];
                        // Unsafe.Add(ref base, i + k) is Unsafe.Add(ref p, k).
                        replacements[read.Add] = read.Offset == 0
                            ? []
                            : native
                                ? [Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(read.Offset)),
                                    Instruction(CilOperation.ConvertNativeInt, new CilOperand.None()), Copy(add)]
                                : [Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(read.Offset)), Copy(add)];
                    }
                }
                // The jump to the condition, or the instruction that falls into the head,
                // sets the references just before the loop runs.
                replacements[head - 1] = entry == head
                    ? [instructions[head - 1], .. prologue]
                    : [.. prologue, instructions[head - 1]];
                // p moves just before i, so a loop that ends with i's update still does, as the
                // array unroller expects, and a jump to the update moves both.
                replacements[increment.Load] = [.. advance, instructions[increment.Load]];
                // Other jumps to the condition go to the one before the head, through the prologue.
                foreach (var redirect in redirects)
                {
                    replacements[redirect] =
                        [Instruction(instructions[redirect].Operation, new CilOperand.BranchTarget(instructions[head - 1].Offset))];
                }
                break;
            }
        }
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with
            {
                MaxStack = body.MaxStack + 2,
                Locals = locals.ToImmutable(),
                LocalSignatureTypes = localTypes.ToImmutable(),
            };
    }

    // Unsafe.Add of the counter to a reference the loop does not write, which
    // no branch enters part way through.
    private List<Read> Reads(
        CilMethodBody body,
        MethodBranchLayout layout,
        int head,
        int back,
        int counter,
        ImmutableHashSet<(bool Argument, int Index)> addressed)
    {
        var instructions = body.Instructions;
        var written = Enumerable.Range(head, back - head)
            .Where(index => instructions[index].Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
            .Select(index => (instructions[index].Operation == CilOperation.StoreArgument, ((CilOperand.Index)instructions[index].Operand).Value))
            .ToHashSet();
        var reads = new List<Read>();
        for (var add = head + 2; add < back; add++)
        {
            if (Intrinsic(instructions[add]) != RuntimeIntrinsic.UnsafeAdd ||
                _calledMethods.Resolve(instructions[add]) is not
                {
                    MethodArguments: [var element],
                    Signature.ParameterTypes: [CliValueKind.ManagedAddress, var offset and (CliValueKind.I4 or CliValueKind.NativeInt)],
                } ||
                // A byte's address is the reference plus the counter, one add as p's advance is; the counter
                // stays live, so p would only add a register (Span.IndexerBench.Indexer5 1.07).
                PrimitiveElements.Size(element) == 1)
            {
                continue;
            }
            int? conversion = Previous(instructions, add, head) is var before && before >= head &&
                instructions[before].Operation is CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt
                ? before
                : null;
            var kind = body.Locals[counter];
            if (Index(instructions, Previous(instructions, conversion ?? add, head), head, counter, kind) is not var (index, step) ||
                Previous(instructions, index, head) is var reference && reference < head ||
                (kind, conversion is null, offset) is not ((CliValueKind.I4, true, CliValueKind.I4) or
                    (CliValueKind.I4, false, CliValueKind.NativeInt) or (CliValueKind.NativeInt, true, CliValueKind.NativeInt)) ||
                Key(instructions[reference]) is not { } variable ||
                written.Contains(variable) || addressed.Contains(variable) ||
                !IsReference(body, variable) ||
                Enumerable.Range(reference + 1, add - reference).Any(next => layout.Sources.ContainsKey(next)))
            {
                continue;
            }
            reads.Add(new(reference, add, step));
        }
        return reads;
    }

    // The counter, or the counter plus a constant k (as the native int k for a
    // native counter), ending at end: its first instruction and k; null otherwise.
    private static (int Start, int Offset)? Index(
        ImmutableArray<CilInstruction> instructions, int end, int head, int counter, CliValueKind kind)
    {
        if (end < head) return null;
        if (instructions[end] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } })
        {
            return local == counter ? (end, 0) : null;
        }
        if (instructions[end].Operation != CilOperation.Add) return null;
        var constant = Previous(instructions, end, head);
        if (kind == CliValueKind.NativeInt && constant >= head &&
            instructions[constant].Operation is CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt)
        {
            constant = Previous(instructions, constant, head);
        }
        var load = Previous(instructions, constant, head);
        return load >= head &&
            instructions[constant] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var k } } &&
            instructions[load] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } && read == counter
            ? (load, k)
            : null;
    }

    // The instruction before index, past any nops, or one before first when there is none.
    private static int Previous(ImmutableArray<CilInstruction> instructions, int index, int first)
    {
        do index--;
        while (index >= first && instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    private static (bool Argument, int Index)? Key(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => (false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => (true, argument),
        _ => null,
    };

    private static bool IsReference(CilMethodBody body, (bool Argument, int Index) variable)
    {
        if (!variable.Argument) return body.Locals[variable.Index] == CliValueKind.ManagedAddress;
        var parameter = body.Method.IsStatic ? variable.Index : variable.Index - 1;
        return parameter >= 0 && body.Method.Signature.ParameterTypes[parameter] == CliValueKind.ManagedAddress;
    }

    private RuntimeIntrinsic? Intrinsic(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance } &&
        _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic)
            ? intrinsic
            : null;

    private static MethodInstanceModel Method(CilInstruction call) => ((CilOperand.MethodInstance)call.Operand).Value;

    private static CilInstruction Copy(CilInstruction instruction) => Instruction(instruction.Operation, instruction.Operand);

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
