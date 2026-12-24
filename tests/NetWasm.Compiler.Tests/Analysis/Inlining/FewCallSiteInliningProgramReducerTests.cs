// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

// The reduction chooses a callee's calls only where the whole program makes two of it, each a direct call outside its
// caller's loops, and the callee is loop-free, makes no call the compiler emits as one, fits the growth bound, asks
// for inlining by none of NoInlining or a known-argument copy, and is not entered from outside the program's IL. Each
// callee here breaks one condition, and its callers are chosen exactly when the condition holds.
public sealed class FewCallSiteInliningProgramReducerTests
{
    private static readonly AssemblyIdentity Assembly = new("FewCallSites");
    private static readonly CliTypeIdentity Type = CliTypeIdentity.Named(Assembly, "Fixture", "Calls", false);
    private static readonly CliTypeIdentity RuntimeAsyncType =
        CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "RuntimeAsync", false);

    private readonly Dictionary<EntityKey, ManagedMethodBody> _methods = [];
    private readonly Dictionary<string, ManagedMethodBody> _constructed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _handled = new(StringComparer.Ordinal);
    private int _token;

    [Fact]
    public void ACalleeIsChosenOnlyWhereEveryConditionHolds()
    {
        var unhandled = Method("Unhandled");
        var handled = Method("Handled");
        _handled.Add(handled.CanonicalName);
        var directVirtual = Method("CallDirectVirtual", type: RuntimeAsyncType);
        var expected = new List<(MethodInstanceModel Caller, MethodInstanceModel Callee)>();

        // Chosen: two calls, by call or by callvirt of a method that is not virtual, of a loop-free callee.
        Expect(Callee("Two"), [Calls(), Calls()]);
        Expect(Callee("TwoByCallvirt"), [Calls(CilOperation.CallVirtual), Calls(CilOperation.CallVirtual)]);
        // Chosen: a callee whose only call the compiler handles, and one at the growth bound.
        Expect(Callee("CallsHandled", [Call(CilOperation.Call, handled)]), [Calls(), Calls()]);
        Expect(Callee("AtGrowthBound", Filler(FewCallSiteInliningProgramReducer.MaximumGrowth - 2)), [Calls(), Calls()]);
        // Chosen: a callee past the growth bound only by its nops, which emit nothing.
        Expect(Callee("PastByNops", [.. Filler(FewCallSiteInliningProgramReducer.MaximumGrowth - 2), .. Nops(16)]),
            [Calls(), Calls()]);
        // Chosen: one caller making both calls, and a call from a constructed body (a known-argument copy's caller).
        var both = Callee("BothFromOne");
        var twice = Add(Method("Twice"), [Call(CilOperation.Call, both), Pop(), Call(CilOperation.Call, both), Pop()]);
        expected.Add((twice, both));
        var fromConstructed = Callee("FromConstructed");
        expected.Add((Add(Method("PlainCaller"), [Call(CilOperation.Call, fromConstructed), Pop()]), fromConstructed));
        var copy = Method("CopyCaller") with
        {
            KnownArguments = KnownArgumentSet.Of([new(0, KnownNull.Instance)]),
        };
        _constructed.Add(copy.CanonicalName, Managed(copy, Ending([Call(CilOperation.Call, fromConstructed), Pop()])));
        expected.Add((copy, fromConstructed));
        // Chosen: a call after the caller's loop, and two callees one caller calls (the caller is optimized again once).
        Expect(Callee("AfterLoop"), [Calls(), callee => [.. Loop(), Call(CilOperation.Call, callee), Pop()]]);
        var pairA = Callee("PairA");
        var pairB = Callee("PairB");
        var pair = Add(Method("Pair"), [Call(CilOperation.Call, pairA), Pop(), Call(CilOperation.Call, pairB), Pop()]);
        expected.AddRange([(pair, pairA), (pair, pairB)]);
        Expect(pairA, [Calls()]);
        Expect(pairB, [Calls()]);
        // A body both maps hold is counted once.
        var shared = Callee("Shared");
        var sharedCaller = Add(Method("SharedCaller"), [Call(CilOperation.Call, shared), Pop()]);
        _constructed.Add(sharedCaller.CanonicalName, _methods[sharedCaller.Definition.Key]);

        // Not chosen: one call, three calls.
        Reject(Callee("One"), [Calls()]);
        Reject(Callee("Three"), [Calls(), Calls(), Calls()]);
        // Not chosen: a call inside a loop, a constrained call, a runtime-async virtual request, a virtual method.
        Reject(Callee("CalledInLoop"), [Calls(), InLoop()]);
        Reject(Callee("CalledInLateLoop"), [Calls(), InLoop(start: 4)]);
        Reject(Callee("Constrained"), [Calls(), callee => [Constrained(), Call(CilOperation.CallVirtual, callee), Pop()]]);
        Reject(Callee("AsyncRequest"),
            [Calls(), callee => [Call(CilOperation.Call, directVirtual), Call(CilOperation.Call, callee), Pop()]]);
        Reject(Callee("Virtual", isVirtual: true), [Calls(CilOperation.CallVirtual), Calls(CilOperation.CallVirtual)]);
        // Not chosen: a callee whose address is also taken, and one also constructed.
        Reject(Callee("AddressTaken"), [Calls(), Calls(), callee => [Call(CilOperation.LoadFunction, callee), Pop()]]);
        Reject(Callee("Constructed"), [Calls(), Calls(), callee => [Call(CilOperation.NewObject, callee), Pop()]]);
        // Not chosen: a handled callee that calls itself, with one other caller (the self call is not a site).
        var recursive = Method("Recursive");
        _handled.Add(recursive.CanonicalName);
        Add(recursive, [Call(CilOperation.Call, recursive), Pop()]);
        Reject(recursive, [Calls()]);
        // Not chosen: a loop, a call of its own of each kind, a call through a pointer, a call by an entity reference.
        Reject(Callee("Loops", Loop()), [Calls(), Calls()]);
        foreach (var operation in new[] { CilOperation.Call, CilOperation.CallVirtual, CilOperation.NewObject,
            CilOperation.LoadFunction, CilOperation.LoadVirtualFunction })
        {
            Reject(Callee($"Makes{operation}", [Call(operation, unhandled), Pop()]), [Calls(), Calls()]);
        }
        Reject(Callee("CallsIndirect",
            [Instruction(CilOperation.CallIndirect, new CilOperand.CallSite(MethodSignatureModel.Create(CliValueKind.I4)))]),
            [Calls(), Calls()]);
        Reject(Callee("CallsEntity", [Instruction(CilOperation.Call, new CilOperand.Entity(new(Assembly, 0x0a000001)))]),
            [Calls(), Calls()]);
        // Not chosen: past the growth bound, NoInlining, a known-argument copy, no body in the program.
        Reject(Callee("PastGrowthBound", Filler(FewCallSiteInliningProgramReducer.MaximumGrowth - 1)), [Calls(), Calls()]);
        Reject(Callee("NoInlining", noInlining: true), [Calls(), Calls()]);
        var known = Method("Known") with { KnownArguments = KnownArgumentSet.Of([new(0, KnownNull.Instance)]) };
        _constructed.Add(known.CanonicalName, Managed(known, Ending([])));
        Reject(known, [Calls(), Calls()]);
        Reject(Method("Bodiless"), [Calls(), Calls()]);
        // Not chosen: a root, an invoked root, an export, the entry point.
        var root = Callee("Root");
        var invoked = Callee("Invoked");
        var exported = Callee("Exported");
        var entry = Callee("Entry");
        foreach (var boundary in new[] { root, invoked, exported, entry }) Reject(boundary, [Calls(), Calls()]);

        var program = ConstantArgumentProgramReducerTests.Program(_methods.Values.First()) with
        {
            EntryPoint = entry.Definition,
            Methods = _methods.ToImmutableDictionary().ToProgramDictionary(),
            Exports = [new("exported", exported.Definition.Key)],
        };
        program = program with { ConstructedMethods = _constructed.ToImmutableDictionary(StringComparer.Ordinal).ToProgramDictionary() };
        var roots = new ReachabilityRoots([], [], [root.Definition.Key]) { InvokedMethods = [invoked.Definition.Key] };
        var choices = new ProgramInliningChoices();
        IMembership<(string Caller, string Callee)> chosen = choices;
        var reducer = new FewCallSiteInliningProgramReducer(choices, new HandledOnly(_handled));

        Assert.Throws<ArgumentNullException>(() => new FewCallSiteInliningProgramReducer(null!, new HandledOnly(_handled)));
        Assert.Throws<ArgumentNullException>(() => new FewCallSiteInliningProgramReducer(choices, null!));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, roots));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(program, null!));
        var result = reducer.Reduce(program, roots);

        Assert.Equal(expected.Select(static pair => pair.Caller.CanonicalName).Distinct().Order(StringComparer.Ordinal),
            result.Keys.Order(StringComparer.Ordinal));
        Assert.All(result.Values, static body => Assert.True(body.OptimizesAgain));
        foreach (var (caller, callee) in expected) Assert.True(chosen.Contains((caller.CanonicalName, callee.CanonicalName)));
        foreach (var body in _methods.Values.Where(body => !result.ContainsKey(body.Method.CanonicalName)))
        {
            Assert.DoesNotContain(body.Body.Instructions, instruction =>
                instruction.Operand is CilOperand.MethodInstance { Value: var callee } &&
                chosen.Contains((body.Method.CanonicalName, callee.CanonicalName)));
        }
        // A call is chosen once, so the next round finds nothing left to choose and the reductions end.
        Assert.Empty(reducer.Reduce(program, roots));

        void Expect(MethodInstanceModel callee, IEnumerable<Func<MethodInstanceModel, CilInstruction[]>> callers)
        {
            foreach (var caller in callers) expected.Add((Add(Method($"{callee.Definition.Name}Caller"), caller(callee)), callee));
        }

        void Reject(MethodInstanceModel callee, IEnumerable<Func<MethodInstanceModel, CilInstruction[]>> callers)
        {
            foreach (var caller in callers) Add(Method($"{callee.Definition.Name}Caller"), caller(callee));
        }
    }

    private static Func<MethodInstanceModel, CilInstruction[]> Calls(CilOperation operation = CilOperation.Call) =>
        callee => [Call(operation, callee), Pop()];

    // The call inside a loop its backward branch closes.
    // A call in a loop that starts at the given offset, after that many filler instructions.
    private static Func<MethodInstanceModel, CilInstruction[]> InLoop(int start = 0) =>
        callee => [.. Filler(start), Call(CilOperation.Call, callee), Pop(),
            Instruction(CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(start))];

    private static CilInstruction[] Loop() =>
        [Instruction(CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0))];

    // Instructions that count toward the body's size, with the two that end it the given count plus two: constant loads,
    // as the reducer reads no stack.
    private static CilInstruction[] Filler(int count) =>
        [.. Enumerable.Range(0, count).Select(static _ => Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)))];

    private static CilInstruction[] Nops(int count) =>
        [.. Enumerable.Range(0, count).Select(static _ => Instruction(CilOperation.Nop, new CilOperand.None()))];

    private MethodInstanceModel Callee(string name, CilInstruction[]? body = null, bool isVirtual = false,
        bool noInlining = false) => Add(Method(name, isVirtual: isVirtual, noInlining: noInlining), body ?? []);

    private MethodInstanceModel Add(MethodInstanceModel method, CilInstruction[] body)
    {
        _methods.Add(method.Definition.Key, Managed(method, Ending(body)));
        return method;
    }

    private MethodInstanceModel Method(string name, bool isVirtual = false, bool noInlining = false,
        CliTypeIdentity? type = null)
    {
        var token = ++_token;
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), name, !isVirtual, signature, 0x2050)
        {
            IsVirtual = isVirtual,
            IsNoInlining = noInlining,
        }, type ?? Type, [], signature);
    }

    private static CilInstruction Call(CilOperation operation, MethodInstanceModel method) =>
        Instruction(operation, new CilOperand.MethodInstance(method));

    private static CilInstruction Pop() => Instruction(CilOperation.Pop, new CilOperand.None());

    private static CilInstruction Constrained() => Instruction(CilOperation.Constrained, new CilOperand.TypeIdentity(Type));

    // Offsets are assigned in order when the body is built.
    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    private static CilInstruction[] Ending(CilInstruction[] body) =>
    [
        .. body.Append(Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)))
            .Append(Instruction(CilOperation.Return, new CilOperand.None()))
            .Select(static (instruction, offset) => instruction with { Offset = offset, NextOffset = offset + 1 }),
    ];

    private static ManagedMethodBody Managed(MethodInstanceModel method, IReadOnlyList<CilInstruction> instructions)
    {
        var body = new CilMethodBody(method.Definition, 8, [], [.. instructions]) { MethodInstance = method };
        return new(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    private sealed class HandledOnly(IReadOnlySet<string> methods) : ICompilerHandledCallClassifier
    {
        public bool Handles(MethodInstanceModel method) => methods.Contains(method.CanonicalName);
    }
}
