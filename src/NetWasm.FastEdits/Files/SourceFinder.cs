// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Projects;

namespace NetWasm.FastEdits.Files;

internal sealed class SourceFinder(IProjectItemReader items, ISourceLister sources, ISearchedFileFinder searched) : ISourceFinder
{
    private readonly IProjectItemReader _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly ISourceLister _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly ISearchedFileFinder _searched = searched ?? throw new ArgumentNullException(nameof(searched));

    public async Task<FoundSources> FindAsync(ProjectEvaluation? project, ProjectSources sources, ImmutableDictionary<string, FileState> inputs, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(inputs);
        if (project is null) throw new BuildNeededException("The project has other C# files, and only a build can tell which.");
        if (project.Found.FirstOrDefault(static path => !Path.Exists(path)) is { } missing) throw new BuildNeededException($"The project looks for {missing}, which is gone.");
        var named = await _items.ReadAsync(project, cancellationToken).ConfigureAwait(false);
        var now = _sources.List(sources.Project, named.Sources, project.OwnFolder);
        var paths = now.Sources.SyntaxTrees.Select(static tree => tree.FilePath).ToHashSet(StringComparer.Ordinal);
        var dropped = sources.States.Keys.Where(path => !paths.Contains(path)).ToList();
        if (dropped.Find(Path.Exists) is { } left) throw new BuildNeededException($"The project does not name {left} any more.");
        // One that is there again and not taken now is none of the project's, like any other.
        var gone = sources.Gone.Except(sources.Gone.Where(Path.Exists)).Union(dropped);
        if (ReferenceEquals(now, sources.Project) && gone.SetEquals(sources.Gone)) return new(sources, inputs);
        var added = paths.Where(path => !sources.States.ContainsKey(path)).ToList();
        if (added.Find(path => named.Others.Contains(Path.GetFullPath(path))) is { } other) throw new BuildNeededException($"The project makes more of {other} than C#.");
        var asked = _searched.FindForSources(added);
        if (asked.Found.FirstOrDefault(path => !inputs.ContainsKey(path)) is { } setting) throw new BuildNeededException($"No build has read {setting}.");
        // As one that was never read, so that a file which is still being written counts only once it is complete.
        var states = sources.States.RemoveRange(dropped).AddRange(added.ToDictionary(static path => path, static _ => new SourceState(default, IsYoung: true)));
        return new(new(now, states) { Gone = gone }, inputs.AddRange(asked.Missing.Except(inputs.Keys).Select(static path => KeyValuePair.Create(path, FileState.Missing))));
    }
}
