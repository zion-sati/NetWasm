// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal sealed class StructuredLeafValidator(IStructuredOccurrenceValidator occurrences) : IStructuredLeafValidator
{
    private readonly IStructuredOccurrenceValidator _occurrences =
        occurrences ?? throw new ArgumentNullException(nameof(occurrences));

    public void Validate(StructuredRegion region, StructuredMethod method, StructuredValidationScope scope)
    {
        switch (region)
        {
            case StructuredCode code:
                _occurrences.Validate(code.Occurrence, method, scope.ActiveGroup, allowConditional: false);
                break;
            case StructuredLoopBreak when scope.LoopDepth == 0:
                throw new InvalidOperationException("A structured loop break has no enclosing loop.");
            case StructuredLoopContinue when scope.LoopDepth == 0:
                throw new InvalidOperationException("A structured loop continuation has no enclosing loop.");
            case StructuredLoopBreak or StructuredLoopContinue:
                break;
            case StructuredDispatcherContinue continuation:
                if (scope.DispatcherDepth == 0)
                    throw new InvalidOperationException("A dispatcher continuation has no enclosing dispatcher.");
                method.RequireBlock(continuation.Target);
                break;
            case StructuredExceptionRegion exception:
                if (!method.ExceptionGroups.ContainsKey(exception.Group))
                    throw new InvalidOperationException("A structured exception region references an unknown group.");
                ValidateContinuation(exception.FallthroughContinuation, exception.Group, method);
                foreach (var continuation in exception.DispatcherContinuations)
                {
                    ValidateContinuation(continuation, exception.Group, method);
                }
                if (exception.DispatcherContinuations.Count != 0 && scope.DispatcherDepth == 0)
                {
                    throw new InvalidOperationException(
                        "An exception continuation routes through a dispatcher " +
                        "without an enclosing dispatcher.");
                }
                break;
            case StructuredSwitch table:
                // The head ends in its first case's test; every other chain block is a case's test or a pop.
                _occurrences.Validate(table.Head, method, scope.ActiveGroup, allowConditional: true);
                method.RequireConditional(table.Head.Block);
                foreach (var block in table.Chain)
                {
                    _occurrences.Validate(block, method, scope.ActiveGroup, allowConditional: true);
                }
                foreach (var target in table.Cases.Append(table.Default))
                {
                    if (!scope.Labels.Contains(target))
                        throw new InvalidOperationException(
                            "A structured switch has no enclosing labeled block for a target.");
                }
                break;
            case StructuredLabelBranch branch:
                if (!scope.Labels.Contains(branch.Target))
                    throw new InvalidOperationException(
                        "A structured label branch has no enclosing labeled block or loop for its target.");
                break;
            default:
                throw new InvalidOperationException($"Unknown structured region {region.GetType().Name}.");
        }
    }

    private static void ValidateContinuation(
        StructuredContinuationId? continuation,
        StructuredExceptionGroupId group,
        StructuredMethod method)
    {
        if (continuation is { } value &&
            !method.ExceptionGroups[group].NormalContinuations.Any(candidate => candidate.Id == value))
        {
            throw new InvalidOperationException("An exception fallthrough references an unknown continuation.");
        }
    }
}
