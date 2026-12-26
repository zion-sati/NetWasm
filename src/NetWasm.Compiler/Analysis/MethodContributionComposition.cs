// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Analysis;

/// <summary>How a compile records what its methods add to the program, for the next compile to compare an edit with.</summary>
internal static class MethodContributionComposition
{
    // A compile that may append (a hot-reload build) keeps the program's items as a set, and fingerprints only what is the
    // method's own; any other compile fingerprints both together and keeps no set.
    public static IMethodContributionFingerprinter CreateFingerprinter(PatchAppendPolicy appends, IReplaceableMethodClassifier replaceable,
        CalleeFacts.ICallerViewFingerprinter callerViews) =>
        new MethodContributionFingerprinter(
            appends == PatchAppendPolicy.Missing ? new NoContributionItems() : Items(new ProgramStringReader()),
            new YoungConstructorChainReader(),
            new ReplaceableMethodCollectionFingerprinter(replaceable,
                new CollectionBehaviorFingerprinter(new CollectionReturnPathAnalyzer(), new UnconditionalSafepointClassifier())),
            appends == PatchAppendPolicy.Missing ? new NoContributedExceptionRegions() : new ContributedExceptionRegionReader(),
            new TypeSwitchGroupFactNamer(),
            callerViews);

    public static IMethodItemFingerprinter CreateItemFingerprinter(PatchAppendPolicy appends) =>
        appends == PatchAppendPolicy.Missing
            ? new MethodItemFingerprinter(Items(new AppendableStringReader()), new ProgramItemHasher())
            : new NoMethodItems();

    // What an edit adds, in a compile that may append.
    public static IMethodContributionItemReader AppendableItems() => Items(new AppendableStringReader());

    private static MethodContributionItemReader Items(IContributedStringReader strings) =>
        new(strings, new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder()));
}
