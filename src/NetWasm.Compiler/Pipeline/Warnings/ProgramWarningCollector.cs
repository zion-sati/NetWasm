// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

internal sealed class ProgramWarningCollector(IEnumerable<IProgramWarningFinder> finders) : IProgramWarningCollector
{
    private readonly ImmutableArray<IProgramWarningFinder> _finders = [.. finders ?? throw new ArgumentNullException(nameof(finders))];

    public ImmutableArray<ProgramWarning> Collect(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        return [.. _finders.SelectMany(finder => finder.Find(program, symbols, preparation))];
    }
}
