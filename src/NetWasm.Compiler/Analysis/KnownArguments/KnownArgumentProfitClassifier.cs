// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IKnownArgumentProfitClassifier
{
    // Whether a call may reach a copy of the callee (IKnownArgumentCopyClassifier) and fixing the argument to the value
    // lets it drop work: a virtual call on it, or a call of a known delegate's Invoke, becomes direct, a null test of it
    // folds, a test of a constant with a constant folds (KnownArgumentUseKind.ConstantTest), or it passes the value on to
    // a callee that profits. A constant counts only where its parameter's type admits it (IKnownConstantDomain). Only a use whose load reads the value on entry, and no
    // value the callee stores to the argument, counts (`comparer ??= X`'s test does). A callee with no ret leaves only by
    // throwing (as the throw helpers do), so it runs at most once on the way out and gets no copy.
    bool Profits(MethodInstanceModel callee, int argument, KnownValue value);
}

// Reads each callee's IL once and memoizes each answer for the compile. An answer depends only on the callee, the
// argument, the value and the compile's fixed metadata, never on which caller asked first, so reachability's memo of
// each method's analysis holds (MemoizingReachableMethodAnalyzer). A callee profits when some chain of callees it passes
// the value on to reaches one that uses it directly. A chain that comes back to a callee still being classified adds
// nothing there, so an answer that met one is provisional. True stands, since its chain is real. False stands once the
// classification that started the search is false: that one met no callee still being classified, and any callee it
// explored that profits would have made it profit too.
internal sealed class KnownArgumentProfitClassifier(
    ICalleeMethodBodyReader bodies,
    IKnownValueBodyAnalyzer analyzer,
    IKnownArgumentUseFinder uses,
    IDispatchTargetResolver dispatchTargets,
    IKnownArgumentCopyClassifier copies,
    IKnownDelegateCallResolver delegateCalls,
    IKnownConstantDomain constants) : IKnownArgumentProfitClassifier
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IKnownValueBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IKnownArgumentUseFinder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ?? throw new ArgumentNullException(nameof(dispatchTargets));
    private readonly IKnownArgumentCopyClassifier _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly IKnownDelegateCallResolver _delegateCalls = delegateCalls ?? throw new ArgumentNullException(nameof(delegateCalls));
    private readonly IKnownConstantDomain _constants = constants ?? throw new ArgumentNullException(nameof(constants));
    private readonly ConcurrentDictionary<string, CalleeUses> _callees = new(StringComparer.Ordinal);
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
        var calleeUses = Uses(callee);
        var held = value is not KnownInt32 ||
            KnownArgumentParameters.TypeOf(callee, argument) is { } type && _constants.Admits(type);
        foreach (var use in calleeUses.Returns && held ? calleeUses.Of(argument) : [])
        {
            switch (use.Kind)
            {
                case KnownArgumentUseKind.NullTest or KnownArgumentUseKind.NullComparison or KnownArgumentUseKind.NullBranch:
                    profits = true;
                    break;
                case KnownArgumentUseKind.ConstantTest:
                    profits = value is KnownInt32;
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

    private CalleeUses Uses(MethodInstanceModel callee) =>
        _callees.GetOrAdd(callee.CanonicalName, _ =>
        {
            if (!_bodies.TryReadMethodBody(callee, out var body))
            {
                return CalleeUses.None;
            }
            var analyzed = _analyzer.Analyze(body,
                Enumerable.Range(0, callee.Signature.ParameterTypes.Length + (callee.Definition.IsStatic ? 0 : 1)));
            return new(argument => _uses.Find(body, analyzed.Validated, analyzed.Origins, argument) is { IsDefault: false } found
                    ? [.. found.Where(use => analyzed.ReadsEntryValue(use.Load))]
                    : default,
                body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Return));
        });

    // A callee's uses of each argument's value on entry, found when first asked, and whether it can return; an argument
    // the body takes the address of has none, and a callee with no body to read has none at all.
    private sealed class CalleeUses(Func<int, ImmutableArray<KnownArgumentUse>> find, bool returns)
    {
        private readonly ConcurrentDictionary<int, ImmutableArray<KnownArgumentUse>> _arguments = new();

        internal static CalleeUses None { get; } = new(static _ => [], true);

        internal bool Returns => returns;

        internal ImmutableArray<KnownArgumentUse> Of(int argument) =>
            _arguments.GetOrAdd(argument, index => find(index) is { IsDefault: false } found ? found : []);
    }
}
