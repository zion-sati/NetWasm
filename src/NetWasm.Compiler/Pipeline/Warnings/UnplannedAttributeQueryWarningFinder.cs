// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

// For each attribute query the settled program's reached code leaves to its run-time path, which throws
// PlatformNotSupportedException when reached, so the build says so first: the method whose code holds it, the
// reference, why the compile did not answer it and what would.
internal sealed class UnplannedAttributeQueryWarningFinder : IProgramWarningFinder
{
    public IEnumerable<ProgramWarning> Find(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        return program.UnplannedAttributeQueries
            .Distinct()
            .OrderBy(static query => query.Method, StringComparer.Ordinal)
            .ThenBy(static query => query.IlOffset)
            .ThenBy(static query => query.Query, StringComparer.Ordinal)
            .Select(static query => new ProgramWarning(DiagnosticCode.UnplannedAttributeQuery, query.Method,
                $"{query.Method} {query.Query}, which NetWasm cannot answer at compile time ({query.Reason}); {query.Outcome}. {query.Remedy}"));
    }
}
