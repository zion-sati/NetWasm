// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

// For each reached UnsafeAccessor whose shape .NET leaves undefined, where desktop reads or writes the wrong
// memory or crashes: it compiles to a body that throws PlatformNotSupportedException when called, so the build says
// so first. An accessor the program carries but never calls costs nothing and is not told of.
internal sealed class UndefinedUnsafeAccessorFinder : IProgramWarningFinder
{
    public IEnumerable<ProgramWarning> Find(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        return program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Where(static body => body.Facts.UndefinedAccessor is not null)
            .Select(static body => (Body: body, Accessor: body.Facts.UndefinedAccessor!))
            .DistinctBy(static undefined => undefined.Accessor)
            .OrderBy(static undefined => undefined.Accessor.Method, StringComparer.Ordinal)
            .Select(undefined => new ProgramWarning(DiagnosticCode.UndefinedUnsafeAccessor, symbols.Format(undefined.Body.Method.Definition),
                $"UnsafeAccessor {undefined.Accessor.Method} has no defined result on .NET: {undefined.Accessor.Reason}. Calling it throws " +
                "PlatformNotSupportedException. Pass a class receiver by value, or reach a value type's field through " +
                "a ref receiver of the value type itself."));
    }
}
