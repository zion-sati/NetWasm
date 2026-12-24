// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class ContributionObstacleFinder(IMissingProgramItemFinder missingItems) : IContributionObstacleFinder
{
    private readonly IMissingProgramItemFinder _missingItems = missingItems ?? throw new ArgumentNullException(nameof(missingItems));

    public string? Find(EditedMethods analyzed, CompilationInputObservation inputs)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(inputs);
        if (!analyzed.Unanalyzed.IsEmpty)
            return $"{analyzed.Unanalyzed[0]} has no instance of its own to analyze alone";
        // A comparison with typeof holds back the code it guards until the whole program can make its type, which a
        // method analyzed alone cannot tell: an edited method that makes one compiles in full.
        if (analyzed.Methods.FirstOrDefault(static method => !method.TypeSwitchGroups.IsEmpty) is { } compares)
            return $"{compares.Method.CanonicalName} compares a Type with typeof, which only a full compile decides";
        // Every virtual call is dispatched by receiver flow, so a contribution also covers what the method gives the flow, as
        // the full compile records it (MethodFlowContributionRecorder).
        var contributions = analyzed.Methods.ToDictionary(method => method.Method.CanonicalName, method => new MethodContributionRecord(
            method.Method.Definition.Key.Assembly.Name, method.Method.Definition.Key.MetadataToken,
            MethodFlowContributionRecorder.Combine(method.Contribution, analyzed.FlowFingerprints[method.Method.CanonicalName])),
            StringComparer.Ordinal);
        return EditedContributions.Compare(EditedContributions.Bodies(inputs.Changes), inputs.Previous.Contributions, contributions)
            .Obstacle ??
            _missingItems.Find(analyzed.Methods, inputs.Previous.Items);
    }
}
