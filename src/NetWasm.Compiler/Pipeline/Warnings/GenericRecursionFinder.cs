// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

// For each method instance the settled program's generic cycle cutoff did not compile: its body throws
// TypeLoadException when called, so the build says so first, as Native AOT's IL3054 does.
internal sealed class GenericRecursionFinder : IProgramWarningFinder
{
    public IEnumerable<ProgramWarning> Find(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        return program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Where(static body => body.Facts.GenericRecursion is not null)
            .Select(static body => (Body: body, Instance: body.Facts.GenericRecursion!.Method))
            .DistinctBy(static cut => cut.Instance, StringComparer.Ordinal)
            .OrderBy(static cut => cut.Instance, StringComparer.Ordinal)
            .Select(cut => new ProgramWarning(DiagnosticCode.GenericRecursion, symbols.Format(cut.Body.Method.Definition),
                $"Generic expansion to '{cut.Instance}' was aborted due to generic recursion. An exception will be thrown at run " +
                "time if this code path is ever reached. Generic recursion also slows compilation and grows the output: " +
                "restructure the program around the source of the recursion."));
    }
}
