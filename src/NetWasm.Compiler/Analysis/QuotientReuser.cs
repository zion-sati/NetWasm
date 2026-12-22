// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Quotients;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A remainder of two values an earlier division divided takes the quotient
// that division found: `value % divisor` after `value / divisor` is
// `value - quotient * divisor`, a multiply where it was a second division, as
// LLVM's DivRemPairs computes it. The division returned, so the divisor is
// not zero and the pair is not MinValue and -1, and the remainder, which
// throws for the same pairs, cannot throw. Each operand is a local, an
// argument or a constant pushed just before the operation, and both are
// integers of one size; a signed remainder takes a signed quotient and an
// unsigned one an unsigned quotient. The quotient is available where every
// path to the remainder divides after the last store to either operand.
// Slots whose address the method takes, or that a handler stores, are left
// alone, as a finally a leave runs could change them on the way to its
// target, and a handler starts with nothing available. Every division whose
// quotient a remainder reuses keeps it in a local.
internal sealed class QuotientReuser(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IQuotientCandidateReader candidates,
    IReusableRemainderFinder reusable,
    IQuotientReuseWriter writer,
    bool enabled) : IQuotientReuser
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IQuotientCandidateReader _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly IReusableRemainderFinder _reusable = reusable ?? throw new ArgumentNullException(nameof(reusable));
    private readonly IQuotientReuseWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled ||
            !body.Instructions.Any(static instruction => instruction.Operation is CilOperation.Remainder or CilOperation.RemainderUnsigned))
        {
            return body;
        }
        var controlFlow = _stacks.Validate(_graphs.Build(body));
        var found = _candidates.Read(controlFlow);
        if (!found.Remainders.Values.Intersect(found.Divisions.Values.Select(static division => division.Key)).Any())
        {
            return body;
        }
        var reused = _reusable.Find(controlFlow.Graph, found);
        return reused.Count == 0 ? body : _writer.Write(body, found, reused);
    }
}
