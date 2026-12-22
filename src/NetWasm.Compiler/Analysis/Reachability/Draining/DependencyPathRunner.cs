// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

// Runs one step for a method with the method's dependency path current. A failure the step raises carries that
// path, unless it already names its own; one that does is rethrown as it is.
internal sealed class DependencyPathRunner(ICompilerDiagnosticProvenanceBinder provenance) : IDependencyPathRunner
{
    private readonly ICompilerDiagnosticProvenanceBinder _provenance = provenance ?? throw new ArgumentNullException(nameof(provenance));

    public void Run<TState>(ReachabilitySession session, MethodInstanceModel method, TState state,
        Action<ReachabilitySession, TState> step)
    {
        var path = session.State.MethodDependencyPaths[method.CanonicalName];
        var source = new CompilerDiagnosticContext(method.Definition.Key, method.CanonicalName);
        var previousPath = session.CurrentDependencyPath;
        session.CurrentDependencyPath = path.Push(new(source, CompilerDependencyKind.MethodDependency));
        try
        {
            step(session, state);
        }
        catch (CompilerException failure)
        {
            var enriched = _provenance.Bind(failure, source, path);
            if (ReferenceEquals(enriched, failure)) throw;
            throw enriched;
        }
        finally
        {
            session.CurrentDependencyPath = previousPath;
        }
    }
}
