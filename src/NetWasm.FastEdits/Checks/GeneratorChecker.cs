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
        // The path begins with the generator's library and class.
        if (kept.Select(static file => file.FilePath).Except(built.Select(static file => file.FilePath)).FirstOrDefault() is { } gone) throw new NoFastEditsException($"The generator of {gone} does not add it in a build.");
        if (built.Select(static file => file.FilePath).Except(kept.Select(static file => file.FilePath)).FirstOrDefault() is { } more) throw new NoFastEditsException($"The generator of {more} adds it only in a build.");
        if (kept.Zip(built).FirstOrDefault(pair => !IsSame(pair.First, pair.Second)) is ({ } file, _)) throw new NoFastEditsException($"The generator of {file.FilePath} makes another one in a build.");
    }

    private static bool IsSame(SyntaxTree one, SyntaxTree other) => one.FilePath == other.FilePath && one.GetText().ContentEquals(other.GetText());
}
