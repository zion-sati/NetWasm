// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

internal interface IBeforeFieldInitEntryInitializer
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A BeforeFieldInit type may initialize at or before the first access to its static fields (ECMA-335 I.8.9.5), but
// O0 and desktop .NET initialize it at the access, so its initializer's effects and failure come after everything
// before that access. A check moves earlier only where nothing that runs between its new place and the access could
// tell the difference: every path from there reaches an access of the type with no instruction on the way that reads
// or writes memory other than the method's own arguments and locals, calls, allocates, may throw, checks another type
// that has an initializer, leaves the method or goes around a loop. Such a check moves to the method's entry, and the
// static field initialization classifier treats the method's other accesses to that type as initialized; or it moves
// before a loop (LoopChecks), and the proof of initialized accesses finds the loop's accesses covered. Either way a loop
// over a static field no longer checks, and keeps references in a root frame across that check, on every iteration.
// A method with exception regions keeps its checks where they are, so an initializer that fails still fails inside the
// region that handles it.
// A static method or constructor of a precise type checks its own type at its entry whatever its paths: invoking it
// triggers that type's initializer (ECMA-335 II.10.5.3.1), so its accesses to the type's fields, and those of the
// type's static methods inlined into it, need no checks of their own.
internal sealed class BeforeFieldInitEntryInitializer(
    IControlFlowGraphBuilder graphs,
    ITypeRepository types,
    IMethodRepository methods,
    IFieldRepository fields,
    bool enabled) : IBeforeFieldInitEntryInitializer
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.ExceptionRegions.IsEmpty || body.Method.Name == ".cctor") return body;
        var initialized = StaticFieldInitializationClassifier.EntryAccesses(body.Instructions)
            .Select(entry => StaticFieldInitializationClassifier.Owner(entry, _fields).InitializationKey)
            .ToHashSet();
        var candidates = body.Instructions
            .Where(StaticFieldInitializationClassifier.IsStaticFieldAccess)
            .Select(access => (Access: access, Owner: StaticFieldInitializationClassifier.Owner(access, _fields)))
            .Where(candidate => !initialized.Contains(candidate.Owner.InitializationKey) &&
                (InitializesOnAccess(candidate.Owner.Type) || IsOwnTriggeredType(body, candidate.Owner)))
            .ToArray();
        if (candidates.Length == 0) return body;

        // The method's own precise type initializes as it is invoked, so its checks go first; then the types whose
        // first access nothing observable precedes, in the order their checks would have run; then the checks that
        // run once before a loop rather than on each iteration.
        var own = candidates.Where(candidate => IsOwnTriggeredType(body, candidate.Owner))
            .DistinctBy(static candidate => candidate.Owner.InitializationKey).ToArray();
        var entry = own.Select(static candidate => candidate.Access).ToList();
        var checkedOwners = initialized;
        checkedOwners.UnionWith(own.Select(static candidate => candidate.Owner.InitializationKey));
        var graph = _graphs.Build(body);
        var (retreating, postorder) = Walk(graph);
        var initializers = new Dictionary<EntityKey, bool>();
        bool Checks(StaticFieldOwner owner)
        {
            if (!initializers.TryGetValue(owner.Type, out var has)) initializers[owner.Type] = has = HasInitializer(owner.Type);
            return has && !checkedOwners.Contains(owner.InitializationKey);
        }
        entry.AddRange(FirstChecks(graph, retreating, Checks, checkedOwners));
        var loops = LoopChecks(graph, retreating, FirstAccesses(graph, retreating, postorder, Checks));
        if (entry.Count == 0 && loops.Count == 0) return body;

        // A branch to the first instruction re-enters the method's body after the entry checks.
        var spliced = RenumberedInstructions.Splice(body,
            [.. body.Instructions.Select(instruction => loops.TryGetValue(instruction.Offset, out var placed) ? placed : [instruction])],
            [.. entry.SelectMany(static access => Check(access))]);
        // A check before a loop sits on what the loop's header starts with.
        return spliced with { MaxStack = Math.Max(body.MaxStack + (loops.Count == 0 ? 0 : 1), 1) };
    }

    private static CilInstruction[] Check(CilInstruction access) =>
    [
        new(-1, -1, CilOperation.LoadStaticFieldAddress, access.Operand),
        new(-1, -1, CilOperation.Pop, new CilOperand.None()),
    ];

    // Checks that run once before a loop rather than on each of its iterations, by the offset of the branch they go
    // before. A loop the method enters only by a branch to its header H from one block P outside the loop (the shape C#
    // compilers give for and while loops), with no check before that branch yet:
    // - where every path from H reaches one BeforeFieldInit type's access first (FirstAccesses), P checks the type before
    //   its branch, and the loop's accesses find it initialized, since P dominates them (InitializedStaticAccessProver);
    // - else where H only computes its test (nothing observable, no static field) and branches into the body B on it, and
    //   every path from B reaches one such type's access first, P runs a copy of the test before its branch: when the
    //   loop would not run, it leaves where H would, so a loop that never runs never initializes the type, as at O0;
    //   otherwise it checks the type and takes its branch to H, which tests again. The branch to H stays the loop's one
    //   way in, the shape the loop passes after this one read, and the check before it dominates the loop. That shape is
    //   C#'s: the body lies between P's branch and H, and H's test branches back into it, so H's fall-through leaves the
    //   loop. H runs twice where the loop runs, so it must write nothing (IsPureTest).
    private Dictionary<int, List<CilInstruction>> LoopChecks(
        ControlFlowGraph graph,
        HashSet<(int From, int To)> retreating,
        CilInstruction?[] first)
    {
        var placed = new Dictionary<int, List<CilInstruction>>();
        var starts = graph.Blocks.ToDictionary(static block => block.Instructions[0].Offset, static block => block.Index);
        foreach (var header in retreating.Select(static edge => edge.To).Distinct())
        {
            var outside = graph.Predecessors[header].Where(block => !retreating.Contains((block, header))).ToArray();
            if (outside.Length != 1) continue;
            var preheader = graph.GetBlock(outside[0]).Instructions;
            var loop = graph.GetBlock(header).Instructions;
            if (preheader[^1] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var target } } jump ||
                target != loop[0].Offset ||
                preheader.Length >= 3 && preheader[^3].Operation == CilOperation.LoadStaticFieldAddress &&
                preheader[^2].Operation == CilOperation.Pop)
            {
                continue;
            }
            if (first[header] is { } access)
            {
                if (InitializesOnAccess(StaticFieldInitializationClassifier.Owner(access, _fields).Type))
                {
                    placed[jump.Offset] = [.. Check(access), jump];
                }
                continue;
            }
            if (loop[^1] is not
                {
                    Operation: >= CilOperation.BranchIfTrue and <= CilOperation.BranchIfLessThanOrEqualUnsigned,
                    Operand: CilOperand.BranchTarget { Offset: var into }
                } test ||
                into <= jump.Offset || into >= loop[0].Offset || !starts.TryGetValue(into, out var body) ||
                !IsPureTest(loop) ||
                first[body] is not { } bodyAccess ||
                !InitializesOnAccess(StaticFieldInitializationClassifier.Owner(bodyAccess, _fields).Type))
            {
                continue;
            }
            // The copy of H's test runs, then: not taken, leave where H falls through; taken, check and branch to H.
            placed[jump.Offset] =
            [
                .. loop.Take(loop.Length - 1),
                test with { Operand = RenumberedInstructions.Local(loop.Length + 1) },
                new(-1, -1, CilOperation.Branch, new CilOperand.BranchTarget(test.NextOffset)),
                .. Check(bodyAccess),
                jump,
            ];
        }
        return placed;
    }

    // For each block, the static field access every path from its start reaches first with nothing observable before
    // it, among those of types with an initializer that is not checked yet (checks); null where paths reach different
    // types first, or something observable, an exit or an edge back into a loop. A block's successors come before it in
    // the postorder, except over edges back into loops, which end the paths, so one pass over the blocks finds them all.
    private CilInstruction?[] FirstAccesses(
        ControlFlowGraph graph,
        HashSet<(int From, int To)> retreating,
        List<int> postorder,
        Func<StaticFieldOwner, bool> checks)
    {
        var first = new CilInstruction?[graph.Blocks.Length];
        foreach (var block in postorder)
        {
            CilInstruction? found = null;
            var ended = false;
            foreach (var instruction in graph.GetBlock(block).Instructions)
            {
                if (StaticFieldInitializationClassifier.IsStaticFieldAccess(instruction) &&
                    checks(StaticFieldInitializationClassifier.Owner(instruction, _fields)))
                {
                    found = instruction;
                    break;
                }
                if (!Unobservable(instruction))
                {
                    ended = true;
                    break;
                }
            }
            if (found is null && !ended)
            {
                var successors = graph.Successors[block];
                foreach (var successor in successors)
                {
                    if (retreating.Contains((block, successor)) || first[successor] is not { } next ||
                        found is not null && !StaticFieldInitializationClassifier.Owner(found, _fields)
                            .Initializes(StaticFieldInitializationClassifier.Owner(next, _fields)))
                    {
                        found = null;
                        break;
                    }
                    found ??= next;
                }
            }
            first[block] = found;
        }
        return first;
    }

    // The checks that move to the entry, in the order they would have run. From the entry the walk follows only
    // instructions nothing else in the program can observe (Unobservable) to the first check of a type with an
    // initializer on every path. Where every path stops at one BeforeFieldInit type's check, that check runs first
    // whichever path the method takes, with nothing observable before it: it moves to the entry, and the walk goes on
    // past that type's accesses. It ends at an observable instruction, an exit, an edge back to a block the walk could
    // have come from (a loop, which might not end), or paths that stop at different types' checks. One walk over the
    // instructions in all, as each resumes where the last stopped.
    // A check that moves joins the checked owners.
    private List<CilInstruction> FirstChecks(
        ControlFlowGraph graph,
        HashSet<(int From, int To)> retreating,
        Func<StaticFieldOwner, bool> checks,
        HashSet<(EntityKey Type, CliTypeIdentity? Instantiation)> checkedOwners)
    {
        var hoisted = new List<CilInstruction>();
        var visited = new HashSet<int> { graph.Entry.Index };
        var pending = new Stack<(int Block, int Index)>();
        pending.Push((graph.Entry.Index, 0));
        var stops = new List<(int Block, int Index, StaticFieldOwner Owner)>();
        while (true)
        {
            while (pending.TryPop(out var at))
            {
                var instructions = graph.GetBlock(at.Block).Instructions;
                var index = at.Index;
                for (; index < instructions.Length; index++)
                {
                    var instruction = instructions[index];
                    if (StaticFieldInitializationClassifier.IsStaticFieldAccess(instruction) &&
                        StaticFieldInitializationClassifier.Owner(instruction, _fields) is var owner && checks(owner))
                    {
                        stops.Add((at.Block, index, owner));
                        break;
                    }
                    if (!Unobservable(instruction)) return hoisted;
                }
                if (index < instructions.Length) continue;
                foreach (var successor in graph.Successors[at.Block])
                {
                    if (retreating.Contains((at.Block, successor))) return hoisted;
                    if (visited.Add(successor)) pending.Push((successor, 0));
                }
            }
            if (stops.Count == 0 || !InitializesOnAccess(stops[0].Owner.Type) ||
                !stops.All(stop => stops[0].Owner.Initializes(stop.Owner)))
            {
                return hoisted;
            }
            var first = stops[0];
            hoisted.Add(graph.GetBlock(first.Block).Instructions[first.Index]);
            checkedOwners.Add(first.Owner.InitializationKey);
            foreach (var stop in stops) pending.Push((stop.Block, stop.Index));
            stops.Clear();
        }
    }

    // A loop header a copy of which can run first: it loads only arguments, locals and constants and computes with them,
    // so it writes nothing (where the loop runs, the header runs twice, and `while (i++ < n)` would count twice), cannot
    // throw and reads no static field; and it works only on values it pushes itself, which its branch consumes.
    private static bool IsPureTest(IEnumerable<CilInstruction> header)
    {
        var depth = 0;
        foreach (var instruction in header)
        {
            if (TestStackEffect(instruction.Operation) is not { } effect) return false;
            depth -= effect.Pops;
            if (depth < 0) return false;
            depth += effect.Pushes;
        }
        return depth == 0;
    }

    // What an operation a pure test may use takes from the stack and puts on it; null for any other operation.
    private static (int Pops, int Pushes)? TestStackEffect(CilOperation operation) => operation switch
    {
        CilOperation.Nop => (0, 0),
        CilOperation.LoadArgument or CilOperation.LoadLocal or CilOperation.LoadInt32 or CilOperation.LoadInt64 or
            CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull => (0, 1),
        CilOperation.Duplicate => (1, 2),
        CilOperation.Pop or CilOperation.BranchIfTrue or CilOperation.BranchIfFalse => (1, 0),
        CilOperation.Negate or CilOperation.OnesComplement or
            >= CilOperation.ConvertInt32 and <= CilOperation.ConvertFloatUnsigned => (1, 1),
        CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or
            CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or
            CilOperation.ShiftRightUnsigned or >= CilOperation.CompareEqual and <= CilOperation.CompareLessThanUnsigned => (2, 1),
        >= CilOperation.BranchIfEqual and <= CilOperation.BranchIfLessThanOrEqualUnsigned => (2, 0),
        _ => null,
    };

    // The edges a depth-first walk from the entry takes to a block still on its path (every cycle has one), and the
    // blocks in the order the walk finishes them.
    private static (HashSet<(int From, int To)> Retreating, List<int> Postorder) Walk(ControlFlowGraph graph)
    {
        var retreating = new HashSet<(int From, int To)>();
        var postorder = new List<int>();
        var onPath = new HashSet<int>();
        var seen = new HashSet<int> { graph.Entry.Index };
        var pending = new Stack<(int Block, int Next)>();
        pending.Push((graph.Entry.Index, 0));
        onPath.Add(graph.Entry.Index);
        while (pending.TryPop(out var at))
        {
            var successors = graph.Successors[at.Block];
            if (at.Next == successors.Length)
            {
                onPath.Remove(at.Block);
                postorder.Add(at.Block);
                continue;
            }
            pending.Push((at.Block, at.Next + 1));
            var successor = successors[at.Next];
            if (onPath.Contains(successor)) retreating.Add((at.Block, successor));
            else if (seen.Add(successor))
            {
                onPath.Add(successor);
                pending.Push((successor, 0));
            }
        }
        return (retreating, postorder);
    }

    // An instruction that reads and writes no memory but the method's own arguments and locals, calls nothing,
    // allocates nothing and cannot throw, so moving an initializer from after it to before it changes nothing the
    // program can see. A static field's address reaches here only where it needs no check; a read of a static field
    // does not, since an initializer may write any static field.
    private static bool Unobservable(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Nop or CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.StoreArgument or
            CilOperation.LoadLocal or CilOperation.LoadLocalAddress or CilOperation.StoreLocal or CilOperation.LoadInt32 or
            CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull or
            CilOperation.LoadString or CilOperation.Duplicate or CilOperation.Pop or CilOperation.Add or
            CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or CilOperation.BitwiseOr or
            CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or
            CilOperation.ShiftRightUnsigned or CilOperation.Negate or CilOperation.OnesComplement or
            CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
            CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or
            CilOperation.ConvertFloat32 or CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned or
            CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
            CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or CilOperation.Branch or
            CilOperation.Switch or CilOperation.LoadFunction or CilOperation.LoadStaticFieldAddress or
            (>= CilOperation.BranchIfTrue and <= CilOperation.BranchIfLessThanOrEqualUnsigned) => true,
        _ => false,
    };

    private bool HasInitializer(EntityKey type) =>
        _types.GetTypeDefinition(type).Methods.Any(method => _methods.GetMethod(method).Name == ".cctor");

    // The method's own precise type, which its invocation initializes.
    private bool IsOwnTriggeredType(CilMethodBody body, StaticFieldOwner owner) =>
        OwnTypeInitialization.TriggeredByInvocation(body.Method) &&
        new StaticFieldOwner(body.Method.DeclaringType, body.MethodInstance?.DeclaringType).Initializes(owner) &&
        _types.GetTypeDefinition(owner.Type) is { IsBeforeFieldInit: false } definition &&
        definition.Methods.Any(method => _methods.GetMethod(method).Name == ".cctor");

    private bool InitializesOnAccess(EntityKey type) =>
        _types.GetTypeDefinition(type) is { IsBeforeFieldInit: true } definition &&
        definition.Methods.Any(method => _methods.GetMethod(method).Name == ".cctor");
}
