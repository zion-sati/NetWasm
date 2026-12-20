// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopInvariantCallHoister
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A loop that calls a pure Math or MathF function of values it does not change,
// such as Burgers' `Math.Pow(nu * dt / dx, 2.0)`, computes the call once ahead
// of its entry jump into a new local and reads the local instead. Pure is
// PureMathCallClassifier's: deterministic, with no effects and no exceptions, so one
// call, even ahead of a loop that runs no iteration, gives every iteration's
// value. The arguments are constants,
// arguments and locals the loop does not write and whose address the method
// never takes, combined by arithmetic that
// cannot throw: no integer division, and calls an enclosing loop already
// moved, now loads of locals no loop writes. This runs before inlining, while the call
// is still a call, so an inlined body cannot leave its branches in the loop and
// the loop stays one straight-line body for the vectorizer.
internal sealed class LoopInvariantCallHoister(
    ICalledMethodResolver calledMethods,
    IPureMathCallClassifier pureCalls,
    IMethodBranchLayoutReader layouts,
    IRoslynLoopFinder loops,
    bool enabled) : ILoopInvariantCallHoister
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IPureMathCallClassifier _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.Instructions.Any(instruction => instruction.Operation == CilOperation.Call &&
                _calledMethods.Resolve(instruction) is { } target && _pureCalls.IsPure(target)))
        {
            return body;
        }

        var instructions = body.Instructions;
        var targets = instructions
            .Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>()
            .Select(static target => target.Offset)
            .ToHashSet();
        // How many instructions before each index a branch lands on, so a window's landings are counted at once. Only a
        // branch lands inside a window: past its first instruction a value of the window is on the stack, and a protected
        // region begins with none, a handler with only its exception.
        var landed = new int[instructions.Length + 1];
        for (var index = 0; index < instructions.Length; index++)
        {
            landed[index + 1] = landed[index] + (targets.Contains(instructions[index].Offset) ? 1 : 0);
        }
        var kinds = new CliValueKind?[instructions.Length];
        var exposed = ExposedSlots.Of(instructions);
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        List<CilInstruction>[]? replacements = null;
        var claimed = new HashSet<int>();
        // Each call an enclosing loop moved, by its index, with its window's first instruction. Loops come outermost
        // first, so a nested loop sees what its enclosing loops moved.
        var hoisted = new Dictionary<int, int>();
        // A loop Roslyn enters through a jump to its test: the body runs from the jump's successor to the backward branch
        // at the test's end. The call's value is computed ahead of the entry jump, so that jump is the loop's only way in.
        foreach (var (jump, _, end) in _loops.Find(_layouts.Read(body)))
        {
            var written = Written(instructions, jump + 1, end);
            written.UnionWith(exposed);

            // The window of each pure call of the loop, by its index, from the first call on: a call whose arguments hold
            // another takes that window whole instead of walking it again.
            var windows = new Dictionary<int, int?>();
            var movable = new List<(int First, int Call, MethodInstanceModel Target)>();
            for (var call = jump + 1; call < end; call++)
            {
                if (claimed.Contains(call) || instructions[call].Operation != CilOperation.Call ||
                    _calledMethods.Resolve(instructions[call]) is not { } target || !_pureCalls.IsPure(target))
                {
                    continue;
                }
                var window = Window(instructions, body, jump + 1, call, target.Signature.ParameterTypes.Length, written, hoisted, windows,
                    kinds);
                windows[call] = window;
                if (window is { } first && landed[call + 1] == landed[first + 1]) movable.Add((first, call, target));
            }

            // The outermost windows: windows nest or lie apart, so from the last call back, one inside the window taken
            // last ends at or after its start, and goes with it.
            var moved = new Stack<(int First, int Call, MethodInstanceModel Target)>();
            for (var index = movable.Count - 1; index >= 0; index--)
            {
                if (moved.TryPeek(out var outer) && movable[index].Call >= outer.First) continue;
                moved.Push(movable[index]);
            }

            List<CilInstruction>? prefix = null;
            foreach (var (first, call, target) in moved)
            {
                replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
                prefix ??= [];
                var type = CliTypeIdentity.Primitive(target.Signature.ReturnType == CliValueKind.F4 ? "f4" : "f8",
                    target.Signature.ReturnType);
                locals.Add(type.StackKind);
                localTypes.Add(type);
                var local = locals.Count - 1;
                for (var index = first; index <= call; index++)
                {
                    // A run an enclosing loop moved goes as what replaced it: the load of its local.
                    if (claimed.Contains(index))
                    {
                        prefix.AddRange(replacements[index]);
                    }
                    else
                    {
                        prefix.Add(new CilInstruction(0, 1, instructions[index].Operation, instructions[index].Operand)
                        {
                            CallSite = instructions[index].CallSite,
                            InlinedFrom = instructions[index].InlinedFrom,
                        });
                    }
                    replacements[index] = [];
                    claimed.Add(index);
                }
                hoisted[call] = first;
                prefix.Add(new CilInstruction(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local)));
                // The first instruction keeps its offset, so a jump to it still lands.
                replacements[first] = [new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(local))];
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
                Locals = locals.ToImmutable(),
                LocalSignatureTypes = localTypes.ToImmutable(),
            };
    }

    // A read of a local or argument the loop writes, or a division that may throw.
    private bool Refused(ImmutableArray<CilInstruction> instructions, CilMethodBody body, int index,
        HashSet<(bool Argument, int Index)> written, CliValueKind?[] kinds) => instructions[index].Operation switch
        {
            CilOperation.LoadLocal => written.Contains((false, ((CilOperand.Index)instructions[index].Operand).Value)),
            CilOperation.LoadArgument => written.Contains((true, ((CilOperand.Index)instructions[index].Operand).Value)),
            // Only a floating division, which cannot throw.
            CilOperation.Divide => Kind(instructions, body, index - 1, kinds) is not (CliValueKind.F4 or CliValueKind.F8),
            _ => false,
        };

    // What the instructions a window may hold pop and push: constants, locals, arguments, arithmetic and conversions
    // between floating values.
    private static readonly FrozenDictionary<CilOperation, (int Pops, int Pushes)?> Shapes =
        new (CilOperation[] Operations, (int Pops, int Pushes)? Shape)[]
        {
            ([CilOperation.LoadInt32, CilOperation.LoadInt64, CilOperation.LoadFloat32, CilOperation.LoadFloat64,
                CilOperation.LoadLocal, CilOperation.LoadArgument], (0, 1)),
            ([CilOperation.Add, CilOperation.Subtract, CilOperation.Multiply, CilOperation.Divide], (2, 1)),
            ([CilOperation.Negate, CilOperation.ConvertFloat32, CilOperation.ConvertFloat64], (1, 1)),
        }
        .SelectMany(static group => group.Operations.Select(operation => KeyValuePair.Create(operation, group.Shape)))
        .ToFrozenDictionary();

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

    // The first instruction of the call's arguments, when they are computed
    // from scratch by constants, unwritten locals and arguments, arithmetic that
    // cannot throw and other pure calls; null otherwise.
    private int? Window(ImmutableArray<CilInstruction> instructions, CilMethodBody body, int start, int call, int count,
        HashSet<(bool Argument, int Index)> written, Dictionary<int, int> hoisted, Dictionary<int, int?> windows,
        CliValueKind?[] kinds)
    {
        var needed = count;
        for (var index = call - 1; index >= start && needed > 0; index--)
        {
            // A run an enclosing loop moved is the load of its local, one value no loop writes. A window holds no branch,
            // so it lies wholly inside this loop or wholly outside, and the walk back meets its call first.
            if (hoisted.TryGetValue(index, out var movedFirst))
            {
                if (--needed == 0) return movedFirst;
                index = movedFirst;
                continue;
            }
            var instruction = instructions[index];
            // A pure call looked at before leaves one value from its own window, which no later move touched: a move
            // that took an argument of it took the call too.
            if (windows.TryGetValue(index, out var inner))
            {
                if (inner is not { } innerFirst) return null;
                if (--needed == 0) return innerFirst;
                index = innerFirst;
                continue;
            }
            if (Shapes.GetValueOrDefault(instruction.Operation) is not { } shape ||
                Refused(instructions, body, index, written, kinds))
            {
                return null;
            }
            needed += shape.Pops - shape.Pushes;
            if (needed == 0) return index;
        }
        return null;
    }

    // The kind an instruction leaves on top of the stack, for the operands of a division; Unknown when that takes more
    // than the instruction itself. Arithmetic leaves its last operand's kind, so a chain of it is walked back once and
    // each instruction's kind kept.
    private CliValueKind Kind(ImmutableArray<CilInstruction> instructions, CilMethodBody body, int index, CliValueKind?[] kinds)
    {
        var origin = index;
        while (kinds[origin] is null && instructions[origin].Operation is CilOperation.Add or CilOperation.Subtract or
            CilOperation.Multiply or CilOperation.Divide or CilOperation.Negate)
        {
            origin--;
        }
        var kind = kinds[origin] ?? Leaves(instructions, body, origin);
        for (var at = origin; at <= index; at++) kinds[at] = kind;
        return kind;
    }

    private CliValueKind Leaves(ImmutableArray<CilInstruction> instructions, CilMethodBody body, int index) =>
        instructions[index] switch
        {
            { Operation: CilOperation.LoadFloat32 or CilOperation.ConvertFloat32 } => CliValueKind.F4,
            { Operation: CilOperation.LoadFloat64 or CilOperation.ConvertFloat64 } => CliValueKind.F8,
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                when (uint)local < (uint)body.Locals.Length => body.Locals[local],
            { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } =>
                Argument(body, argument),
            { Operation: CilOperation.Call } when _calledMethods.Resolve(instructions[index]) is { } target =>
                target.Signature.ReturnType,
            _ => CliValueKind.Unknown,
        };

    private static CliValueKind Argument(CilMethodBody body, int argument)
    {
        var parameters = body.Method.Signature.ParameterTypes;
        var index = body.Method.IsStatic ? argument : argument - 1;
        return (uint)index < (uint)parameters.Length ? parameters[index] : CliValueKind.Unknown;
    }
}
