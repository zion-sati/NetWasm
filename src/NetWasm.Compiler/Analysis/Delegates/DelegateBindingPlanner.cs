// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;

namespace NetWasm.Compiler.Analysis.Delegates;

internal sealed class DelegateBindingPlanner(
    ITypeRelationshipClassifier relationships,
    IManagedMethodIdentityFactory identities) : IDelegateBindingPlanner
{
    private readonly ITypeRelationshipClassifier _relationships = relationships ??
        throw new ArgumentNullException(nameof(relationships));
    private readonly IManagedMethodIdentityFactory _identities = identities ??
        throw new ArgumentNullException(nameof(identities));

    public ImmutableArray<ManagedDelegateBinding> Plan(
        IEnumerable<MethodInstanceModel> invokes,
        IEnumerable<MethodInstanceModel> targets)
    {
        ArgumentNullException.ThrowIfNull(invokes);
        ArgumentNullException.ThrowIfNull(targets);

        var orderedInvokes = invokes
            .DistinctBy(invoke => invoke.CanonicalName)
            .OrderBy(invoke => invoke.CanonicalName, StringComparer.Ordinal)
            .ToArray();
        var orderedTargets = targets
            .DistinctBy(target => target.CanonicalName)
            .OrderBy(target => target.CanonicalName, StringComparer.Ordinal)
            .ToArray();
        // A target can bind an Invoke only when they have the same shape: the same number of values (after a closed
        // static target's first), the same type at every value that is not a reference (Bind adapts nothing else),
        // and a reference wherever the other has one. Targets are filed by shape once, open and closed apart, so
        // each Invoke is tried against the targets of its shape alone, not against every callable method; each keeps
        // its place in the ordered list, so the bindings come out in the same order as trying every pair would.
        var open = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var closed = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var index = 0; index < orderedTargets.Length; index++)
        {
            var target = orderedTargets[index];
            var parameters = target.Signature.ParameterSignatureTypes;
            File(open, Shape(parameters.AsSpan(), target.Signature.ReturnSignatureType), index);
            if (target.Definition.IsStatic && parameters.Length > 0 &&
                parameters[0].StackKind == CliValueKind.ManagedReference)
            {
                File(closed, Shape(parameters.AsSpan()[1..], target.Signature.ReturnSignatureType), index);
            }
        }
        var bindings = ImmutableArray.CreateBuilder<ManagedDelegateBinding>();
        foreach (var invoke in orderedInvokes)
        {
            var shape = Shape(invoke.Signature.ParameterSignatureTypes.AsSpan(), invoke.Signature.ReturnSignatureType);
            var openTargets = open.GetValueOrDefault(shape);
            var closedTargets = closed.GetValueOrDefault(shape);
            var nextOpen = 0;
            var nextClosed = 0;
            while (nextOpen < (openTargets?.Count ?? 0) || nextClosed < (closedTargets?.Count ?? 0))
            {
                var index = nextClosed >= (closedTargets?.Count ?? 0) ||
                    nextOpen < (openTargets?.Count ?? 0) && openTargets![nextOpen] < closedTargets![nextClosed]
                        ? openTargets![nextOpen++]
                        : closedTargets![nextClosed++];
                var binding = Bind(invoke, orderedTargets[index]);
                if (binding is not null)
                {
                    bindings.Add(binding);
                }
            }
        }

        return bindings.ToImmutable();

        static void File(Dictionary<string, List<int>> shapes, string shape, int index)
        {
            if (!shapes.TryGetValue(shape, out var targets))
            {
                shapes.Add(shape, targets = []);
            }
            targets.Add(index);
        }
    }

    // The values a binding adapts, in order, then the return: a reference stands for any reference (Bind checks that
    // it converts), every other type for itself.
    private static string Shape(ReadOnlySpan<CliTypeIdentity> parameters, CliTypeIdentity returnType)
    {
        var shape = new System.Text.StringBuilder();
        foreach (var parameter in parameters)
        {
            Append(shape, parameter);
            shape.Append(';');
        }
        shape.Append("->");
        Append(shape, returnType);
        return shape.ToString();

        static void Append(System.Text.StringBuilder shape, CliTypeIdentity type) =>
            shape.Append(type.StackKind == CliValueKind.ManagedReference ? "&ref" : type.CanonicalName);
    }

    private ManagedDelegateBinding? Bind(
        MethodInstanceModel invoke,
        MethodInstanceModel target)
    {
        var invokeParameters = invoke.Signature.ParameterSignatureTypes;
        var targetParameters = target.Signature.ParameterSignatureTypes;
        // A static method with one parameter more than the Invoke closes over its first, a
        // reference the delegate holds as its target. Plan files each target by its shape, so any other target
        // reaches here with the Invoke's number of values.
        var closed = target.Definition.IsStatic && targetParameters.Length == invokeParameters.Length + 1 &&
            targetParameters[0].StackKind == CliValueKind.ManagedReference;
        if (closed)
        {
            targetParameters = targetParameters[1..];
        }

        var parameterBindings =
            ImmutableArray.CreateBuilder<ManagedDelegateValueBinding>(
                invokeParameters.Length);
        for (var index = 0; index < invokeParameters.Length; index++)
        {
            var parameter = BindValue(invokeParameters[index], targetParameters[index]);
            if (parameter is null)
            {
                return null;
            }

            parameterBindings.Add(parameter);
        }

        var returnBinding = BindValue(
            target.Signature.ReturnSignatureType,
            invoke.Signature.ReturnSignatureType);
        return returnBinding is null
            ? null
            : new ManagedDelegateBinding(
                _identities.Create(invoke),
                _identities.Create(target),
                invoke,
                target,
                parameterBindings.ToImmutable(),
                returnBinding)
            {
                ClosedOverFirstArgument = closed,
            };
    }

    private ManagedDelegateValueBinding? BindValue(
        CliTypeIdentity source,
        CliTypeIdentity target)
    {
        if (source.Equals(target))
        {
            return new(source, target, ManagedDelegateAdaptation.Identity);
        }

        return source.StackKind == CliValueKind.ManagedReference &&
               target.StackKind == CliValueKind.ManagedReference &&
               _relationships.Classify(source, target).IsAssignmentCompatible
            ? new(source, target, ManagedDelegateAdaptation.ReferenceConversion)
            : null;
    }
}
