// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class RuntimeExceptionRootSeederTests
{
    // What the program itself starts with comes first.
    [Fact]
    public void AProgramHasEveryOrdinaryExceptionBesideItsOwnRoots()
    {
        var closure = new ExpansionSession();
        foreach (var exception in OrdinaryRuntimeExceptions.All)
            if (exception.TypeName is { } name) closure.World.Define(name);
        closure.World.Define(RuntimeExceptionGetters.TypeName, 0,
            [.. OrdinaryRuntimeExceptions.All.Select(static exception => RuntimeExceptionGetters.MethodName(exception.Kind))]);
        var inner = new Inner();

        new RuntimeExceptionRootSeeder(inner).Seed(closure.Session, null, ReachabilityRoots.Empty, []);

        Assert.Equal(0, Assert.Single(inner.ExceptionsBefore));
        Assert.True(closure.Ledger.ImplicitExceptions.SetEquals(OrdinaryRuntimeExceptions.All.Select(static exception => exception.Kind)));
    }

    // JavaScript interop's come with the imports of a program that has it.
    [Fact]
    public void AllButThoseOfJavaScriptAreOrdinary() => Assert.Equal([ManagedExceptionKind.JSException, ManagedExceptionKind.JSImportFailure],
        Enum.GetValues<ManagedExceptionKind>().Except(OrdinaryRuntimeExceptions.All.Select(static exception => exception.Kind)));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("inner", () => new RuntimeExceptionRootSeeder(null!));
        Assert.Throws<ArgumentNullException>("session", () => new RuntimeExceptionRootSeeder(new Inner()).Seed(null!, null, ReachabilityRoots.Empty, []));
    }

    private sealed class Inner : IReachabilityRootSeeder
    {
        public List<int> ExceptionsBefore { get; } = [];

        public void Seed(ReachabilitySession session, MethodDefinitionModel? entryPoint, ReachabilityRoots roots,
            IReadOnlyList<ProgramExport> exports) => ExceptionsBefore.Add(session.State.ImplicitExceptions.Count);
    }
}
