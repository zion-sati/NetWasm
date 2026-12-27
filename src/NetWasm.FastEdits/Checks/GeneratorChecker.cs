// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using NetWasm.FastEdits.Edits;

namespace NetWasm.FastEdits.Checks;

/// <summary>
/// Runs all generators from the start, as a build does. During an edit they run only for what Roslyn sees change, so one that
/// reads something by itself can have left an old file.
/// </summary>
internal sealed class GeneratorChecker : IEditChecker
{
    public void Check(SessionState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        var project = state.Sources.Project;
        var kept = project.Generators.GetRunResult().GeneratedTrees;
        var built = project.UnusedGenerators.RunGenerators(project.Sources, cancellationToken).GetRunResult().GeneratedTrees;
        // A run that is stopped can end without a word, and without some of the files.
        cancellationToken.ThrowIfCancellationRequested();
        if (kept.Length != built.Length) throw new NoFastEditsException("The generators add other files in a build.");
        if (kept.Zip(built).FirstOrDefault(pair => !IsSame(pair.First, pair.Second)) is ({ } file, _))
            throw new NoFastEditsException($"A generator makes another {Path.GetFileName(file.FilePath)} in a build.");
    }

    private static bool IsSame(SyntaxTree one, SyntaxTree other) => one.FilePath == other.FilePath && one.GetText().ContentEquals(other.GetText());
}
