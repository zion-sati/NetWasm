// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// How many times a method's blocks are emitted: a protected block's code stands wherever its region does, with the code of
// its continuations.
internal sealed class EmittedCode(StructuredMethod method)
{
    private readonly Dictionary<(StructuredExceptionGroupId, StructuredContinuationId?, bool), double> _groups = [];

    public static double Blocks(StructuredMethod method) => new EmittedCode(method).Of(method.Body);

    private double Of(StructuredSequence? sequence) => sequence?.Regions.Sum(Of) ?? 0;

    private double Of(StructuredRegion region) => region switch
    {
        StructuredCode => 1,
        StructuredSequence sequence => Of(sequence),
        StructuredLabeledBlock labeled => Of(labeled.Body),
        StructuredLabeledLoop loop => Of(loop.Body),
        StructuredSwitch switched => 1 + switched.Chain.Length,
        StructuredIf conditional => 1 + Of(conditional.WhenTrue) + Of(conditional.WhenFalse),
        StructuredLoop loop => 1 + Of(loop.Body) + Of(loop.ContinueBody) + Of(loop.ExitBody),
        StructuredPostTestLoop loop => 1 + Of(loop.Body) + Of(loop.ContinueBody) + Of(loop.ExitBody),
        StructuredDispatcher dispatcher => dispatcher.Blocks.Length + dispatcher.Exits.Sum(exit => Of(exit.Body)),
        StructuredExceptionRegion exception => Of(exception),
        _ => 0,
    };

    // The continuation that follows the region, those a dispatcher takes and those that go on in the enclosing block's
    // continuation have no code with it.
    private double Of(StructuredExceptionRegion region)
    {
        var form = (region.Group, region.FallthroughContinuation, region.DispatcherContinuations.IsEmpty);
        if (_groups.TryGetValue(form, out var known)) return known;
        var group = method.ExceptionGroups[region.Group];
        var enclosing = group.Parent is { } parent
            ? method.ExceptionGroups[parent].NormalContinuations.Select(continuation => continuation.Target).ToHashSet()
            : [];
        return _groups[form] = group.ProtectedParts.Sum(Of) +
            group.Clauses.Sum(clause => Of(clause.HandlerBody) + Of(clause.FilterBody)) +
            group.NormalContinuations
                .Where(continuation => continuation.Id != region.FallthroughContinuation &&
                    !region.DispatcherContinuations.Contains(continuation.Id) && !enclosing.Contains(continuation.Target))
                .Sum(continuation => Of(continuation.Body)) +
            (group.ContinuationDispatcher is { } dispatcher ? Of(dispatcher) : 0);
    }

    private double Of(StructuredExceptionPart part) => part switch
    {
        StructuredExceptionCode code => Of(code.Body),
        StructuredNestedExceptionGroup nested => Of(new StructuredExceptionRegion(nested.Group, null)),
        _ => 0,
    };
}
