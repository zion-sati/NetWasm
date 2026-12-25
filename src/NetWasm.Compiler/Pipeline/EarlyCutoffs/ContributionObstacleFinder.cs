// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Suspensions;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class ContributionObstacleFinder(IMissingProgramItemFinder missingItems, ISuspensionPointReader suspensions) : IContributionObstacleFinder
{
    private readonly IMissingProgramItemFinder _missingItems = missingItems ?? throw new ArgumentNullException(nameof(missingItems));
    private readonly ISuspensionPointReader _suspensions = suspensions ?? throw new ArgumentNullException(nameof(suspensions));

    public string? Find(WrittenMethods written, UnitProgramFacts program, CompilationInputObservation inputs, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(metadata);
        var analyzed = written.Analyzed;
        if (!analyzed.Unanalyzed.IsEmpty)
            return $"{analyzed.Unanalyzed[0]} has no instance of its own to analyze alone";
        // A comparison with typeof holds back the code it guards until the whole program can make its type, which a
        // method analyzed alone cannot tell: an edited method that makes one compiles in full.
        if (analyzed.Methods.FirstOrDefault(static method => !method.TypeSwitchGroups.IsEmpty) is { } compares)
            return $"{compares.Method.CanonicalName} compares a Type with typeof, which only a full compile decides";
        // Only a full compile records where calls can wait, or tells whether those that do can go on.
        if (analyzed.Methods.FirstOrDefault(method => !_suspensions.Read(method.Body.Body, metadata.Fields)
            .SequenceEqual(inputs.Previous.Suspensions.GetValueOrDefault(method.Method.CanonicalName, []))) is { } waits)
            return $"{waits.Method.CanonicalName} waits at other places";
        // A method the last full compile did not have adds only itself, which its callers' code names.
        var contributions = analyzed.Methods.Where(method => !written.Appended.ContainsKey(method.Method.CanonicalName)).ToDictionary(method => method.Method.CanonicalName, method => new MethodContributionRecord(
            method.Method.Definition.Key.Assembly.Name, method.Method.Definition.Key.MetadataToken,
            analyzed.Contributions[method.Method.CanonicalName]),
            StringComparer.Ordinal);
        return EditedContributions.Compare(EditedContributions.Bodies(inputs.Changes), inputs.Previous.Contributions, contributions)
            .Obstacle ??
            _missingItems.Find(analyzed, inputs.Previous.Items, program, metadata);
    }
}
