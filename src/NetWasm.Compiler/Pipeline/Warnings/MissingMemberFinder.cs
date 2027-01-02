// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

// For each reached method whose IL names a member its declaring type lacks: the method compiles to a body that
// throws MissingMethodException or MissingFieldException when called, as Native AOT compiles it.
internal sealed class MissingMemberFinder : IProgramWarningFinder
{
    public IEnumerable<ProgramWarning> Find(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        return program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Where(static body => body.Facts.MissingMember is not null)
            .Select(static body => (Body: body, Member: body.Facts.MissingMember!))
            .DistinctBy(static missing => (missing.Member.Method, missing.Member.Member))
            .OrderBy(static missing => missing.Member.Method, StringComparer.Ordinal)
            .ThenBy(static missing => missing.Member.Member, StringComparer.Ordinal)
            .Select(missing => new ProgramWarning(DiagnosticCode.MissingApi, symbols.Format(missing.Body.Method.Definition),
                $"{missing.Member.Method} references '{missing.Member.Member}', which NetWasm does not have; calling it throws " +
                $"{missing.Member.ExceptionType["System.".Length..]}. Use an API NetWasm has, keep the call unreached, or set " +
                "NetWasmMissingApiAsError to make this an error."));
    }
}
