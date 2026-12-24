// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class ReachabilityImportApplierTests
{
    private static readonly ReachabilityImportAnalysis Nothing = new(true, [], [], [], [], [], [], null, null, [], null);

    private readonly ExpansionSession _closure = new();
    private readonly Boundaries _boundaries = new();

    [Fact]
    public void AddsWhatTheImportsBoundaryNeeds()
    {
        var world = _closure.World;
        var (box, boxType) = world.Define("Test.Box");
        var (plain, _) = world.Define("Test.Plain");
        world.Define("System.OutOfMemoryException");
        world.Define(RuntimeExceptionGetters.TypeName, 0, "GetOutOfMemoryException");
        var array = CliTypeIdentity.SzArray(boxType);
        var convert = ExpansionFixtures.Instance("Convert", boxType, 0x06000100);
        var enqueued = ExpansionFixtures.Instance("Complete", boxType, 0x06000101);
        var field = new FieldInstanceModel(
            new(new(ExpansionFixtures.Assembly, 0x04000001), box, "Handle", CliValueKind.I4, false), boxType,
            CliTypeIdentity.FromStackKind(CliValueKind.I4));
        var script = ExpansionFixtures.Definition("Script", box, 0x06000102);
        var wit = ExpansionFixtures.Definition("Wit", box, 0x06000103);
        var callback = new HostCallbackDeclaration(script.Key, 0, convert, "callback");
        var binding = new JavaScriptAsyncMethodBinding(script.Key, default, boxType, convert, convert, convert);
        var names = new EnumMetadataRequirement(box, default);

        Apply(Nothing with
        {
            ConstructedTypes = [array],
            AllocatedTypes = [boxType],
            Types = [plain],
            Fields = [field],
            EnqueuedMethods = [enqueued],
            Exceptions = [new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException")],
            JavaScriptImport = script,
            WitImport = wit,
            HostCallbacks = [callback],
            JavaScriptAsyncBinding = binding,
            EnumMetadataRequirements = [names],
            Conversions = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("Convert", convert),
            JavaScriptExportBoundary = true,
        });

        var ledger = _closure.Ledger;
        Assert.Equal([array], ledger.ConstructedTypes);
        Assert.Contains(boxType, ledger.AllocatedTypes);
        Assert.Contains(plain, ledger.Types);
        Assert.True(ledger.TypeDependencyPaths.ContainsKey(world.GetTypeIdentity(plain).CanonicalName));
        Assert.Equal([field.Definition.Key], ledger.Fields);
        Assert.Contains(enqueued.CanonicalName, ledger.GeneratedCallees);
        Assert.Equal([ManagedExceptionKind.OutOfMemory], ledger.ImplicitExceptions);
        Assert.Same(script, Assert.Single(ledger.JavaScriptImports).Value);
        Assert.Same(wit, Assert.Single(ledger.WitImports).Value);
        Assert.Equal([callback], ledger.HostCallbacks);
        Assert.Same(binding, Assert.Single(ledger.JavaScriptAsyncBindings).Value);
        Assert.Equal([names], ledger.EnumMetadataRequirements);
        Assert.Same(convert, ledger.JavaScriptConversions["Convert"]);
        Assert.Equal(1, _boundaries.Recorded);
    }

    [Fact]
    public void AnImportWithNoNeedsAddsNothing()
    {
        Apply(Nothing);

        var ledger = _closure.Ledger;
        Assert.Empty(ledger.JavaScriptImports);
        Assert.Empty(ledger.WitImports);
        Assert.Empty(ledger.JavaScriptAsyncBindings);
        Assert.Empty(ledger.Types);
        Assert.Equal(0, _boundaries.Recorded);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var applier = new ReachabilityImportApplier(_closure.World, _boundaries);
        Assert.Throws<ArgumentNullException>(() => applier.Apply(null!, Nothing));
        Assert.Throws<ArgumentNullException>(() => applier.Apply(_closure.Session, null!));
    }

    private void Apply(ReachabilityImportAnalysis analysis) =>
        new ReachabilityImportApplier(_closure.World, _boundaries).Apply(_closure.Session, analysis);

    private sealed class Boundaries : IJavaScriptExportBoundaryRecorder
    {
        public int Recorded { get; private set; }

        public void Record(ReachabilitySession session) => Recorded++;
    }
}
