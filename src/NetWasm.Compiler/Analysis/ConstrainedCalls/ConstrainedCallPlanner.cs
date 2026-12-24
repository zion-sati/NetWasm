// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

internal sealed class ConstrainedCallPlanner : IConstrainedCallPlanner
{
    private readonly IInheritedToStringFinder _toStrings;
    private readonly IConstrainedInstanceBinder _instances;
    private readonly IConstrainedCallClassifier _classifier;
    private readonly IReadOnlyDictionary<ConstrainedCallKind, IConstrainedEditBuilder> _builders;

    public ConstrainedCallPlanner(
        IInheritedToStringFinder toStrings,
        IConstrainedInstanceBinder instances,
        IConstrainedCallClassifier classifier,
        IReadOnlyDictionary<ConstrainedCallKind, IConstrainedEditBuilder> builders)
    {
        _toStrings = toStrings ?? throw new ArgumentNullException(nameof(toStrings));
        _instances = instances ?? throw new ArgumentNullException(nameof(instances));
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        _builders = builders ?? throw new ArgumentNullException(nameof(builders));
        foreach (var kind in Enum.GetValues<ConstrainedCallKind>().Where(kind => !_builders.ContainsKey(kind)))
        {
            throw new ArgumentException($"No edit builder is registered for {kind}.", nameof(builders));
        }
    }

    public ConstrainedCallEdit Plan(ConstrainedCallSite site)
    {
        if (site.Call.Operation is CilOperation.Call or CilOperation.CallVirtual &&
            _toStrings.Find(site) is { } byReference)
        {
            return new ConstrainedCallEdit(
                true,
                site.Call with
                {
                    Operation = CilOperation.Call,
                    Operand = new CilOperand.MethodInstance(byReference),
                },
                null);
        }
        var call = new ResolvedConstrainedCall(site, _instances.Bind(site));
        return _builders[_classifier.Classify(call)].Build(call);
    }
}
