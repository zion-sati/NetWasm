// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ArrayStores;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core.ArrayStores;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Analysis.ArrayStores;

public sealed class ArrayStoreTestProgramBuilderTests
{
    private static readonly CliTypeIdentity Node = CliTypeIdentity.Named(EmissionFixtures.App, "", "Node", false);

    private static ReachableProgram Program => new(null, ProgramCollections.EmptyDictionary<EntityKey, ManagedMethodBody>(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    [Fact]
    public void AProgramGetsTheTestsOfTheTypesItAllocates()
    {
        ImmutableArray<ArrayStoreTest> tests = [new(Node, [])];
        var ledger = new ReachabilityLedger();
        var inner = EmissionFixtures.Fake<IReachableProgramBuilder>((_, _) => Program);
        var builder = new ArrayStoreTestProgramBuilder(inner, EmissionFixtures.Fake<IArrayStoreTestPlanner>((_, _) => tests));

        Assert.Equal(tests, builder.Build(null, [], ReachabilityLedgerSnapshot.From(ledger), null!, null!).ArrayStoreTests);
        Assert.Throws<ArgumentNullException>("state", () => builder.Build(null, [], null!, null!, null!));
    }

    [Fact]
    public void NeedsItsParts()
    {
        Assert.Throws<ArgumentNullException>("inner", () => new ArrayStoreTestProgramBuilder(null!, EmissionFixtures.Fake<IArrayStoreTestPlanner>((_, _) => null)));
        Assert.Throws<ArgumentNullException>("tests", () => new ArrayStoreTestProgramBuilder(EmissionFixtures.Fake<IReachableProgramBuilder>((_, _) => null), null!));
    }
}
