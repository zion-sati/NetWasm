// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization;

// A virtual or interface call on an object of a known class calls that class's method: a query over a List reads it as an
// IEnumerable<T>, and its GetEnumerator is List's own. The class is known where the object is made, and where it is held as
// a class nothing extends. A boxed struct is no such object, as its methods take an address. Only a receiver that is not
// null, as a call checks none. A call that no value returns from stays (CallStops): the class's method may well return elsewhere.
internal sealed class ExactClassCallRewriter(
    ICalledMethodResolver calledMethods,
    IDelegateMethodClassifier delegateMethods,
    ITypeFactBodyAnalyzer analyzer,
    IReferenceTypeFactReader facts,
    IExactTargetResolver targets,
    INonNullBodyFlow nonNull) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
    private readonly ITypeFactBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IReferenceTypeFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IExactTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly INonNullBodyFlow _nonNull = nonNull ?? throw new ArgumentNullException(nameof(nonNull));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { } method || !body.Instructions.Any(CallsVirtually)) return body;
        // Asked first: few virtual calls have a receiver that is known not to be null, and the types take longer to read.
        var proven = _nonNull.Solve(body, method).ProvenReceivers.ToHashSet();
        TypeFactBody? analyzed = null;
        var known = new Dictionary<int, MethodInstanceModel>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (body.Instructions[index] is { } call && proven.Contains(call.Offset) && CallsVirtually(call) &&
                CilPrefixes.FirstOf(body.Instructions, index) == index && CallStops.After(body, index) is not { RuledOut: true } &&
                _calledMethods.Resolve(call) is { } declared &&
                _facts.Read(analyzed ??= _analyzer.Analyze(body), index, declared.ArgumentCount - 1) is { IsExact: true, Type: { IsValueType: false } type } &&
                _targets.Resolve(declared, type) is { } target)
            {
                known.Add(call.Offset, target);
            }
        }
        return known.Count > 0
            ? body with
            {
                Instructions = [.. body.Instructions.Select(instruction => known.TryGetValue(instruction.Offset, out var target)
                    ? instruction with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(target) }
                    : instruction)],
            }
            : body;
    }

    // A delegate's Invoke is virtual, and the runtime's.
    private bool CallsVirtually(CilInstruction instruction) =>
        instruction.Operation == CilOperation.CallVirtual &&
        _calledMethods.Resolve(instruction) is { Definition.IsVirtual: true } declared &&
        _delegateMethods.Classify(declared) == DelegateMethodKind.None;
}
