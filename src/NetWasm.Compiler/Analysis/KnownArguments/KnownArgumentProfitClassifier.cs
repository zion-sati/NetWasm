// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IKnownArgumentProfitClassifier
{
    // Whether a call may reach a copy of the callee (IKnownArgumentCopyClassifier) and fixing the argument to the value
    // lets it drop work: a virtual call on it, or a call of a known delegate's Invoke, becomes direct, a null test,
    // isinst or comparison of its class folds (a cast it always passes is not worth a copy), a test of a constant with
    // a constant folds (KnownArgumentUseKind.ConstantTest), or it passes the value on to a callee that profits. A
    // constant counts only where its parameter's type admits it (IKnownConstantDomain). Only the uses
    // ICalleeArgumentUseReader gives count (`comparer ??= X`'s test does).
    bool Profits(MethodInstanceModel callee, int argument, KnownValue value);
}

// Memoizes each answer for the compile. An answer depends only on the callee, the
// argument, the value and the compile's fixed metadata, never on which caller asked first, so reachability's memo of
// each method's analysis holds (MemoizingReachableMethodAnalyzer). A callee profits when some chain of callees it passes
// the value on to reaches one that uses it directly. A chain that comes back to a callee still being classified adds
// nothing there, so an answer that met one is provisional. True stands, since its chain is real. False stands once the
// classification that started the search is false: that one met no callee still being classified, and any callee it
// explored that profits would have made it profit too.
internal sealed class KnownArgumentProfitClassifier(
    ICalleeArgumentUseReader uses,
    IDispatchTargetResolver dispatchTargets,
    IKnownArgumentCopyClassifier copies,
    IKnownDelegateCallResolver delegateCalls,
    IKnownConstantDomain constants,
    ITypeTestDecider typeTests) : IKnownArgumentProfitClassifier
{
    private readonly ICalleeArgumentUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ?? throw new ArgumentNullException(nameof(dispatchTargets));
    private readonly IKnownArgumentCopyClassifier _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly IKnownDelegateCallResolver _delegateCalls = delegateCalls ?? throw new ArgumentNullException(nameof(delegateCalls));
    private readonly ITypeTestDecider _typeTests = typeTests ?? throw new ArgumentNullException(nameof(typeTests));
    private readonly IKnownConstantDomain _constants = constants ?? throw new ArgumentNullException(nameof(constants));
    private readonly ConcurrentDictionary<(string Callee, int Argument, string Value), bool> _answers = new();

    public bool Profits(MethodInstanceModel callee, int argument, KnownValue value)
    {
        ArgumentNullException.ThrowIfNull(callee);
        ArgumentNullException.ThrowIfNull(value);
        if (!_copies.Copies(callee) || value is KnownInt32 constant &&
            (KnownArgumentParameters.TypeOf(callee, argument) is not { } type || !_constants.Admits(type, constant.Value)))
        {
            return false;
        }
        List<(string, int, string)> provisional = [];
        var profits = Classify(callee, argument, value, [], provisional).Profits;
        if (!profits)
        {
            foreach (var key in provisional)
            {
                _answers.TryAdd(key, false);
            }
        }
        return profits;
    }

    private (bool Profits, bool MetVisiting) Classify(
        MethodInstanceModel callee,
        int argument,
        KnownValue value,
        HashSet<(string, int, string)> visiting,
        List<(string, int, string)> provisional)
    {
        var key = (callee.CanonicalName, argument, value.CanonicalText);
        if (_answers.TryGetValue(key, out var known))
        {
            return (known, false);
        }
        if (!visiting.Add(key))
        {
            return (false, true);
        }
        var metVisiting = false;
        var profits = false;
        var held = value is not KnownInt32 ||
            KnownArgumentParameters.TypeOf(callee, argument) is { } type && _constants.Admits(type);
        foreach (var use in held ? _uses.Read(callee, argument) : [])
        {
            switch (use.Kind)
            {
                case KnownArgumentUseKind.NullTest or KnownArgumentUseKind.NullComparison or KnownArgumentUseKind.NullBranch:
                    profits = true;
                    break;
                case KnownArgumentUseKind.ConstantTest:
                    profits = value is KnownInt32;
                    break;
                case KnownArgumentUseKind.TypeTest:
                    profits = value.ExactType is { } tested &&
                        _typeTests.Decide(new(tested, IsExact: true), use.Tested!) != TypeTestAnswer.Unknown;
                    break;
                case KnownArgumentUseKind.TypeComparison:
                    profits = value.ExactType is not null;
                    break;
                case KnownArgumentUseKind.Receiver:
                    profits = value is KnownDelegateObject bound && _delegateCalls.Resolve(bound, use.Callee!) is not null ||
                        value.ExactType is { } exact &&
                        _dispatchTargets.Resolve(use.Callee!, exact)?.Method is { Definition.HasManagedBody: true };
                    break;
                case KnownArgumentUseKind.PassedOn when _copies.Copies(use.Callee!):
                    var (passes, met) = Classify(use.Callee!, use.CalleeArgument, value, visiting, provisional);
                    profits = passes;
                    metVisiting |= met;
                    break;
            }
            if (profits)
            {
                break;
            }
        }
        visiting.Remove(key);
        if (profits || !metVisiting)
        {
            _answers.TryAdd(key, profits);
        }
        else
        {
            provisional.Add(key);
        }
        return (profits, metVisiting && !profits);
    }
}
