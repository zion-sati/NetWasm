// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.Draining;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Draining.DrainFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

public sealed class DependencyPathRunnerTests
{
    private static readonly MethodInstanceModel Run = Method("Run");

    private static DrainSession Discovered()
    {
        var drain = new DrainSession();
        drain.Ledger.MethodDependencyPaths.Add(Run.CanonicalName, ImmutableStack<CompilerDependencyStep>.Empty);
        return drain;
    }

    private static CompilerException Failure() => new(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata, "bad"));

    [Fact]
    public void RunsTheStepWithTheMethodsPathCurrent()
    {
        var drain = Discovered();
        var depth = 0;

        new DependencyPathRunner(new Binder(null)).Run(drain.Session, Run, 0,
            (session, _) => depth = System.Linq.Enumerable.Count(session.CurrentDependencyPath));

        Assert.Equal(1, depth);
        Assert.Empty(drain.Session.CurrentDependencyPath);
    }

    [Fact]
    public void BindsAFailureToThePathUnlessItNamesItsOwn()
    {
        var drain = Discovered();
        var failure = Failure();
        var bound = Failure();

        Assert.Same(bound, Assert.Throws<CompilerException>(() => new DependencyPathRunner(new Binder(bound))
            .Run(drain.Session, Run, failure, static (_, thrown) => throw thrown)));
        Assert.Same(failure, Assert.Throws<CompilerException>(() => new DependencyPathRunner(new Binder(null))
            .Run(drain.Session, Run, failure, static (_, thrown) => throw thrown)));
        Assert.Empty(drain.Session.CurrentDependencyPath);
    }

    [Fact]
    public void RequiresTheBinder() => Assert.Throws<ArgumentNullException>(() => new DependencyPathRunner(null!));

    private sealed class Binder(CompilerException? bound) : ICompilerDiagnosticProvenanceBinder
    {
        public CompilerException Bind(CompilerException failure, CompilerDiagnosticContext source,
            ImmutableStack<CompilerDependencyStep> path) => bound ?? failure;
    }
}
