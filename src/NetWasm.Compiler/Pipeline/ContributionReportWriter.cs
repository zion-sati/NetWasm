// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

// Whether every analyzed instance of an edited method added what it added last time, as a line of the compile's report.
internal sealed class ContributionReportWriter : IContributionReportWriter
{
    public string Describe(CompilationInputs previous, CompilationInputs current, CompilationInputChanges changes)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(changes);
        var edited = EditedContributions.Bodies(changes);
        if (edited.Count == 0 || previous.Contributions.Count == 0)
            return "contributions: no edited methods to compare\n";
        var contributions = EditedContributions.Compare(edited, previous.Contributions, current.Contributions);
        var kept = contributions.Kept;
        List<string> changed = [.. contributions.Changed, .. contributions.Gone.Select(name => name + " (no longer analyzed)")];
        return $"contributions: {kept} kept, {changed.Count} changed" +
            (changed.Count == 0 ? "" : ": " + string.Join(", ", changed)) + "\n";
    }
}
