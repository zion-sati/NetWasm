// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Guards;

// The rounds, then once more with a test of the class ahead of a call whose own method makes an object. The test copies what
// uses the object, so it stays only if the object went on the path of the class, and a method gets one at most.
//
// A call the method was read with may still turn out to run one method, which needs no test. So it waits until the program's
// flow has named what it can (ClassTestProgramReducer), unless the method cannot be optimized again then.
internal sealed class ClassTestRounds(
    IInliningRounds rounds,
    IDeclaredClassCallFinder calls,
    ClassTestChoices choices,
    IReceiverDependentCallClassifier receiverDependentCalls,
    IClassTestWriter tests,
    IReplaceableObjectCounter counter,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks) : IInliningRounds
{
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IDeclaredClassCallFinder _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ClassTestChoices _choices = choices ?? throw new ArgumentNullException(nameof(choices));
    private readonly IReceiverDependentCallClassifier _receiverDependentCalls =
        receiverDependentCalls ?? throw new ArgumentNullException(nameof(receiverDependentCalls));
    private readonly IClassTestWriter _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IReplaceableObjectCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    // Each try is every round over the method again, so without a bound a method with many such calls would take that many
    // times as long to compile. The calls beyond it stay as they are, as those do whose test goes: they make their objects
    // and use them through the interface, with the same result.
    internal const int MaximumTries = 4;

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = _rounds.Inline(method);
        var name = method.Method.CanonicalName;
        List<DeclaredClassCall> calls = [];
        HashSet<long>? tested = null;
        bool? isLast = null;
        foreach (var call in _calls.Find(body))
        {
            var site = body.Instructions[call.Index].CallSite;
            if (site != 0 && (tested ??= Tested(body)).Contains(site)) continue;
            if (site <= 0 || _choices.Contains((name, site)) || (isLast ??= IsLast(body))) calls.Add(call);
            else _choices.Record(name, site);
        }
        if (calls.Count == 0) return body;

        // A call in a loop makes an object each time round, so it is first to get the method's one test.
        var loops = LoopSpans.Of(body);
        foreach (var call in calls.OrderByDescending(call => LoopSpans.Contain(loops, body.Instructions[call.Index].Offset)).Take(MaximumTries))
        {
            var written = _rounds.Inline(new(method.Method, _stacks.Validate(_graphs.Build(_tests.Write(body, call)))));
            if (!StillCalls(written, call.Own) && !MakesOthers(body, written)) return written;
        }

        return body;
    }

    // The calls that have their test: a test keeps the key of its call, as the call for the other classes does, and a method is
    // optimized more than once.
    private static HashSet<long> Tested(CilMethodBody body) =>
        [.. body.Instructions.Where(static instruction => instruction.Operation == CilOperation.GetObjectType).Select(static instruction => instruction.CallSite)];

    // Whether no later optimization of the method can test a call: an inlined body brought one that depends on its receivers
    // (ClassTestProgramReducer).
    private bool IsLast(CilMethodBody body) => body.Instructions.Any(instruction =>
        instruction is { Operation: CilOperation.CallVirtual, CallSite: <= 0, Operand: CilOperand.MethodInstance { Value: { Definition.IsVirtual: true } called } } &&
        _receiverDependentCalls.DependsOnReceivers(called));

    private static bool StillCalls(CilMethodBody tested, MethodInstanceModel own) =>
        tested.Instructions.Any(instruction => instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var called } } &&
            called.CanonicalName == own.CanonicalName);

    // An object of a class the method made none of is the called method's, still there.
    private bool MakesOthers(CilMethodBody body, CilMethodBody tested)
    {
        var before = _counter.Count(body);
        return _counter.Count(tested).Keys.Any(made => !before.ContainsKey(made));
    }
}
