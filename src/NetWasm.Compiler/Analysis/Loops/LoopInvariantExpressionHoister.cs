// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopInvariantExpressionHoister
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A loop that computes, with branches, a value from values it never changes,
// such as an inlined helper that searches a vector it was given
// (dotnet/performance's SeekUnroll: `foundIndex = FindByte(ref vector)` a
// billion times), computes the value once ahead of its entry jump into a new
// local and reads the local instead. Cranelift already moves branch-free pure
// values out of loops, but not branches, so only an expression with a branch
// of its own moves.
//
// The loop is entered only through that jump, so the value is ready on every
// way in, and the expression runs on every iteration, outside the arms of the
// loop's branches and its handlers, so the loop never pays for one a rare path
// needs. The expression is a run of instructions that leaves one value on the
// stack it began with: constants, and scalar or vector arguments and locals
// the loop does not write and whose address the method never takes, arithmetic, comparisons and
// conversions that cannot throw (no integer division, no checked operations),
// pure calls (Math and MathF functions, vector reinterpretation, and a vector
// element read at a constant index inside the vector), forward branches that
// stay inside the run, and temporaries the run writes before it reads them on
// every path and nothing outside it touches. Such a run gives the same value on
// every iteration and cannot throw, so computing it once, even ahead of a loop
// that runs no iteration, gives every iteration's value.
internal sealed class LoopInvariantExpressionHoister(
    ICalledMethodResolver calledMethods,
    IRuntimeIntrinsicRegistry intrinsics,
    IPureMathCallClassifier pureCalls,
    IMethodBranchLayoutReader layouts,
    IRoslynLoopFinder loops,
    IHandlerInstructionFinder handlers,
    ISkippableLoopInstructionFinder skippable,
    bool enabled) : ILoopInvariantExpressionHoister
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IPureMathCallClassifier _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IHandlerInstructionFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
    private readonly ISkippableLoopInstructionFinder _skippable = skippable ?? throw new ArgumentNullException(nameof(skippable));

    // The most instructions an expression reads from one start. Each start is read on its own, so without a bound a long
    // run that cannot end as an expression is read again from each of its instructions; with it the work is linear in
    // the loop. An expression longer than this is not moved whole, though a shorter one it starts with can be.
    internal const int MaximumExpressionLength = 1024;

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Branch))
        {
            return body;
        }

        var instructions = body.Instructions;
        var layout = _layouts.Read(body);
        var targets = layout.Targets;
        var landings = Landings.Of(layout.Sources, instructions.Length);
        var nextBranch = NextBranches(instructions, targets);
        var accesses = LocalAccesses.Of(instructions, body.Locals.Length);
        var handlers = _handlers.Find(body);
        var boundaries = body.ExceptionRegions
            .SelectMany(static region => (int?[])
            [
                region.TryOffset, region.TryOffset + region.TryLength,
                region.HandlerOffset, region.HandlerOffset + region.HandlerLength, region.FilterOffset,
            ])
            .OfType<int>()
            .ToHashSet();
        var exposed = ExposedSlots.Of(instructions);
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[]? replacements = null;
        var claimed = new HashSet<int>();
        var depth = 0;
        // A loop Roslyn enters through a jump to its test, and only through it: the body runs from the jump's successor
        // to the backward branch at the test's end.
        foreach (var (jump, _, end) in _loops.Find(layout))
        {
            var written = Written(instructions, jump + 1, end);
            written.UnionWith(exposed);
            var rare = _skippable.Find(targets, handlers, jump, end);

            List<CilInstruction>? prefix = null;
            for (var first = jump + 1; first < end;)
            {
                // An expression holds a forward branch, so a start with none before the test's branch begins none.
                if (claimed.Contains(first) || rare[first - jump - 1] || nextBranch[first] >= end ||
                    Expression(body, targets, first, Math.Min(end, first + MaximumExpressionLength), written, landings, boundaries,
                        accesses) is not { } expression)
                {
                    first++;
                    continue;
                }
                var (last, kind, height) = expression;
                depth = Math.Max(depth, height);
                replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
                prefix ??= [];
                var type = kind switch
                {
                    CliValueKind.I4 => CliTypeIdentity.Primitive("i4", kind),
                    CliValueKind.I8 => CliTypeIdentity.Primitive("i8", kind),
                    CliValueKind.F4 => CliTypeIdentity.Primitive("f4", kind),
                    _ => CliTypeIdentity.Primitive("f8", kind),
                };
                locals.Add(kind);
                localTypes.Add(type);
                var local = locals.Count - 1;
                // The copy's branches land on its own instructions, and a branch
                // past its end on the store that keeps the value.
                var copyStart = prefix.Count;
                for (var index = first; index < last; index++)
                {
                    var instruction = instructions[index];
                    var operand = instruction.Operand is CilOperand.BranchTarget
                        ? RenumberedInstructions.Local(copyStart + targets[index] - first)
                        : instruction.Operand;
                    prefix.Add(new CilInstruction(0, 1, instruction.Operation, operand) { CallSite = instruction.CallSite, InlinedFrom = instruction.InlinedFrom });
                    replacements[index] = [];
                    claimed.Add(index);
                }
                prefix.Add(new CilInstruction(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local)));
                // The first instruction keeps its offset, so a jump to it still lands.
                replacements[first] = [new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(local))];
                first = last;
            }
            if (prefix is not null)
            {
                replacements![jump] = [.. prefix, instructions[jump]];
            }
        }
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with
            {
                // The copies run on whatever the entry jump has on the stack.
                MaxStack = body.MaxStack + depth,
                Locals = locals.ToImmutable(),
                LocalSignatureTypes = localTypes.ToImmutable(),
            };
    }

    // The end (exclusive), value kind and stack height of the longest expression
    // that starts at first and ends before limit, or null when none with a branch does.
    private (int Last, CliValueKind Kind, int Height)? Expression(
        CilMethodBody body,
        int[] targets,
        int first,
        int limit,
        HashSet<(bool Argument, int Index)> written,
        Landings landings,
        HashSet<int> boundaries,
        LocalAccesses accesses)
    {
        var instructions = body.Instructions;
        var state = new State([], []);
        var reachable = true;
        var pending = new Dictionary<int, State>();
        var branches = 0;
        var height = 0;
        var candidates = new List<(int Last, CliValueKind Kind, int Height)>();
        for (var index = first; index < limit; index++)
        {
            if (pending.Remove(index, out var arriving))
            {
                if (reachable && !state.Matches(arriving)) break;
                state = reachable ? state.Meet(arriving) : arriving;
                reachable = true;
            }
            // Code no path reaches, a landing for any branch from outside the run,
            // or a protected region's edge ends the expression. A branch from
            // before the run can land in it: the loop's own entry jump lands on the
            // test, where a run that began in the body may end. The copy moves the
            // run's instructions ahead of that jump, so a landing past the run's
            // first instruction would arrive where a value it pushed is missing.
            if (!reachable ||
                index > first && landings.FromOutside(index, first) ||
                index > first && boundaries.Contains(instructions[index].Offset))
            {
                break;
            }
            if (!Step(body, targets, first, index, state, pending, written, ref reachable, ref branches))
            {
                break;
            }
            // No instruction here holds more values within its step than before or after it.
            height = Math.Max(height, state.Stack.Count);
            // The run so far is an expression when every path through it leaves
            // one scalar value and every branch in it has landed. Past an
            // unconditional jump, which lands at the end, the jump's state is the
            // only one that arrives.
            var next = index + 1;
            // Targets are keys, so every branch waiting lands at next when at most one waits, there.
            if (branches > 0 && (pending.Count == 0 || pending.Count == 1 && pending.ContainsKey(next)) &&
                End(reachable ? state : pending[next], reachable && pending.TryGetValue(next, out var atEnd) ? atEnd : null) is { } kind)
            {
                candidates.Add((next, kind, height));
            }
        }
        // The longest run whose temporaries nothing else touches.
        for (var candidate = candidates.Count - 1; candidate >= 0; candidate--)
        {
            if (Temporaries(instructions, first, candidates[candidate].Last, accesses)) return candidates[candidate];
        }
        return null;
    }

    // The value kind at the expression's end, from the path that reaches it and
    // a branch that also lands there; null unless each leaves the same single scalar.
    private static CliValueKind? End(State state, State? arriving)
    {
        if (state.Stack is not [var kind] || arriving is not null && !state.Matches(arriving))
        {
            return null;
        }
        return kind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 ? kind : null;
    }

    // Applies one instruction to the stack and the temporaries written on the
    // way to it; false for an instruction an expression cannot contain.
    private bool Step(
        CilMethodBody body,
        int[] targets,
        int first,
        int index,
        State state,
        Dictionary<int, State> pending,
        HashSet<(bool Argument, int Index)> written,
        ref bool reachable,
        ref int branches)
    {
        var instructions = body.Instructions;
        var instruction = instructions[index];
        var stack = state.Stack;
        switch (instruction.Operation)
        {
            case CilOperation.Nop:
                return true;
            case CilOperation.LoadInt32:
                stack.Add(CliValueKind.I4);
                return true;
            case CilOperation.LoadInt64:
                stack.Add(CliValueKind.I8);
                return true;
            case CilOperation.LoadFloat32:
                stack.Add(CliValueKind.F4);
                return true;
            case CilOperation.LoadFloat64:
                stack.Add(CliValueKind.F8);
                return true;
            case CilOperation.LoadLocal when instruction.Operand is CilOperand.Index { Value: var local } &&
                (uint)local < (uint)body.Locals.Length && Scalar(body.Locals[local]):
                // A local the loop changes is read only as a temporary this run wrote.
                if (written.Contains((false, local)) && !state.Assigned.Contains(local)) return false;
                stack.Add(body.Locals[local]);
                return true;
            case CilOperation.LoadArgument when instruction.Operand is CilOperand.Index { Value: var argument }:
                if (written.Contains((true, argument)) || Argument(body, argument) is not { } kind) return false;
                stack.Add(kind);
                return true;
            case CilOperation.StoreLocal when instruction.Operand is CilOperand.Index { Value: var local } &&
                (uint)local < (uint)body.Locals.Length:
                if (stack.Count == 0) return false;
                stack.RemoveAt(stack.Count - 1);
                state.Assigned.Add(local);
                return true;
            case CilOperation.Duplicate:
                if (stack.Count == 0) return false;
                stack.Add(stack[^1]);
                return true;
            case CilOperation.Pop:
                return Pop(stack, 1);
            case CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or
                CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor:
                return Binary(stack, integerAllowed: true);
            case CilOperation.Divide or CilOperation.Remainder:
                // Only a floating division or remainder, which cannot throw.
                return Binary(stack, integerAllowed: false);
            case CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned:
                if (!Pop(stack, 1)) return false;
                return stack.Count > 0;
            case CilOperation.Negate or CilOperation.OnesComplement:
                return stack.Count > 0;
            case CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned:
                if (!Pop(stack, 2)) return false;
                stack.Add(CliValueKind.I4);
                return true;
            case CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned:
                return Convert(stack, CliValueKind.I4);
            case CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned:
                return Convert(stack, CliValueKind.I8);
            case CilOperation.ConvertFloat32:
                return Convert(stack, CliValueKind.F4);
            case CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned:
                return Convert(stack, CliValueKind.F8);
            case CilOperation.Branch:
                if (targets[index] <= index || !Arrive(pending, targets[index], state.Copy())) return false;
                reachable = false;
                branches++;
                return true;
            case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                return Pop(stack, 1) && Conditional(targets, index, state, pending, ref branches);
            case CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or
                CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanUnsigned or
                CilOperation.BranchIfGreaterThanOrEqualSigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
                CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanUnsigned or
                CilOperation.BranchIfLessThanOrEqualSigned or CilOperation.BranchIfLessThanOrEqualUnsigned:
                return Pop(stack, 2) && Conditional(targets, index, state, pending, ref branches);
            case CilOperation.Call when _calledMethods.Resolve(instruction) is { } method && Pure(instructions, first, index, method):
                var arguments = method.Signature.ParameterTypes.Length + (method.Definition.IsStatic ? 0 : 1);
                if (!Pop(stack, arguments)) return false;
                if (method.Signature.ReturnType != CliValueKind.Void) stack.Add(method.Signature.ReturnType);
                return true;
            default:
                return false;
        }
    }

    // A branch inside the run lands ahead of it.
    private static bool Conditional(int[] targets, int index, State state, Dictionary<int, State> pending, ref int branches)
    {
        if (targets[index] <= index || !Arrive(pending, targets[index], state.Copy())) return false;
        branches++;
        return true;
    }

    private static bool Arrive(Dictionary<int, State> pending, int target, State state)
    {
        if (!pending.TryGetValue(target, out var earlier))
        {
            pending.Add(target, state);
            return true;
        }
        if (!earlier.Matches(state)) return false;
        pending[target] = earlier.Meet(state);
        return true;
    }

    // A pure call that cannot throw: a Math or MathF function, a vector
    // reinterpretation, or a vector element read at a constant index inside the
    // vector, which the emitter folds to that lane's extract.
    private bool Pure(ImmutableArray<CilInstruction> instructions, int first, int index, MethodInstanceModel method)
    {
        if (_pureCalls.IsPure(method)) return true;
        if (!_intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic)) return false;
        return intrinsic switch
        {
            RuntimeIntrinsic.SimdReinterpret => true,
            RuntimeIntrinsic.SimdGetElement =>
                index > first &&
                instructions[index - 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var lane } } &&
                Lanes(method) is { } lanes && (uint)lane < (uint)lanes,
            _ => false,
        };
    }

    // The lane count of the vector a GetElement reads: a 16-byte vector of its
    // element type.
    private static int? Lanes(MethodInstanceModel method)
    {
        var element = method.Definition.IsStatic
            ? method.MethodArguments.FirstOrDefault()
            : method.DeclaringType.TypeArguments.FirstOrDefault();
        return element?.CanonicalName switch
        {
            "primitive:i1" or "primitive:u1" => 16,
            "primitive:i2" or "primitive:u2" or "primitive:char" => 8,
            "primitive:i4" or "primitive:u4" or "primitive:f4" => 4,
            "primitive:i8" or "primitive:u8" or "primitive:f8" => 2,
            _ => null,
        };
    }

    // Every temporary the run writes is written before it is read on each path
    // (checked as the run is read) and touched nowhere else in the method.
    private static bool Temporaries(
        ImmutableArray<CilInstruction> instructions,
        int first,
        int last,
        LocalAccesses accesses)
    {
        for (var index = first; index < last; index++)
        {
            if (instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } &&
                !accesses.Within(local, first, last))
            {
                return false;
            }
        }
        return true;
    }

    // For each instruction, the first forward branch at or after it: Expression counts these, and a run with none is
    // no expression.
    private static int[] NextBranches(ImmutableArray<CilInstruction> instructions, int[] targets)
    {
        var next = new int[instructions.Length + 1];
        next[instructions.Length] = instructions.Length;
        for (var index = instructions.Length - 1; index >= 0; index--)
        {
            next[index] = targets[index] > index && instructions[index].Operation is CilOperation.Branch or
                CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.BranchIfEqual or
                CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or
                CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
                CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanSigned or
                CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualSigned or
                CilOperation.BranchIfLessThanOrEqualUnsigned
                ? index
                : next[index + 1];
        }
        return next;
    }

    // The first and last instruction that reads, writes or takes the address of each local, so a run can tell in
    // constant time that nothing outside it touches a local.
    private sealed class LocalAccesses
    {
        private readonly int[] _first;
        private readonly int[] _last;

        private LocalAccesses(int[] first, int[] last) => (_first, _last) = (first, last);

        internal static LocalAccesses Of(ImmutableArray<CilInstruction> instructions, int locals)
        {
            var first = Enumerable.Repeat(int.MaxValue, locals).ToArray();
            var last = Enumerable.Repeat(-1, locals).ToArray();
            for (var index = 0; index < instructions.Length; index++)
            {
                if (instructions[index] is
                    {
                        Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                        Operand: CilOperand.Index { Value: var local },
                    } && (uint)local < (uint)locals)
                {
                    first[local] = Math.Min(first[local], index);
                    last[local] = index;
                }
            }
            return new LocalAccesses(first, last);
        }

        // The run's temporaries are locals its stores name, which reading the run checked are the method's.
        internal bool Within(int local, int first, int last) =>
            _first[local] >= first && _last[local] < last;
    }

    // The nearest and farthest instruction that branches to each landing, so a run can tell in constant time whether a
    // branch from outside it lands on one of its instructions.
    private sealed class Landings
    {
        private readonly int[] _nearest;
        private readonly int[] _farthest;

        private Landings(int[] nearest, int[] farthest) => (_nearest, _farthest) = (nearest, farthest);

        internal static Landings Of(Dictionary<int, List<int>> sources, int length)
        {
            var nearest = Enumerable.Repeat(int.MaxValue, length).ToArray();
            var farthest = Enumerable.Repeat(-1, length).ToArray();
            foreach (var (landing, from) in sources)
            {
                nearest[landing] = from.Min();
                farthest[landing] = from.Max();
            }
            return new Landings(nearest, farthest);
        }

        // A branch from before the run's first instruction, or from this instruction or past it, lands here.
        internal bool FromOutside(int index, int first) => _nearest[index] < first || _farthest[index] >= index;
    }

    // The locals and arguments the loop writes or takes the address of.
    private static HashSet<(bool Argument, int Index)> Written(ImmutableArray<CilInstruction> instructions, int start, int end)
    {
        var written = new HashSet<(bool, int)>();
        for (var index = start; index <= end; index++)
        {
            switch (instructions[index])
            {
                case { Operation: CilOperation.StoreLocal or CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } }:
                    written.Add((false, local));
                    break;
                case { Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } }:
                    written.Add((true, argument));
                    break;
            }
        }
        return written;
    }

    private static bool Pop(List<CliValueKind> stack, int count)
    {
        if (stack.Count < count) return false;
        stack.RemoveRange(stack.Count - count, count);
        return true;
    }

    private static bool Binary(List<CliValueKind> stack, bool integerAllowed)
    {
        if (stack.Count < 2) return false;
        var right = stack[^1];
        var left = stack[^2];
        if (!integerAllowed && (left is not (CliValueKind.F4 or CliValueKind.F8) || right is not (CliValueKind.F4 or CliValueKind.F8)))
        {
            return false;
        }
        stack.RemoveAt(stack.Count - 1);
        stack[^1] = left == right ? left : left is CliValueKind.F4 or CliValueKind.F8 ? left : right;
        return true;
    }

    private static bool Convert(List<CliValueKind> stack, CliValueKind kind)
    {
        if (stack.Count == 0) return false;
        stack[^1] = kind;
        return true;
    }

    private static CliValueKind? Argument(CilMethodBody body, int argument)
    {
        if (!body.Method.IsStatic)
        {
            if (argument == 0) return null;
            argument--;
        }
        var parameters = body.Method.Signature.ParameterTypes;
        return (uint)argument < (uint)parameters.Length && Scalar(parameters[argument]) ? parameters[argument] : null;
    }

    // A value read by value: a reference or address would read memory the loop may change.
    private static bool Scalar(CliValueKind kind) =>
        kind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.V128;

    // The value kinds on the stack above the expression's start, and the
    // temporaries written on every path to this point.
    private sealed record State(List<CliValueKind> Stack, HashSet<int> Assigned)
    {
        public State Copy() => new([.. Stack], [.. Assigned]);

        public bool Matches(State other) => Stack.SequenceEqual(other.Stack);

        // Where two paths meet, a temporary counts as written only when both wrote it.
        public State Meet(State other) => new([.. Stack], [.. Assigned.Intersect(other.Assigned)]);
    }
}
