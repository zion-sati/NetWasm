// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Files;

/// <summary>
/// Many programs save a file in steps: they empty it and write it, or delete it and make a new one. So a text counts only if the
/// file has the same state before and after it was read.
/// </summary>
internal sealed class SourceRefresher(IFileStateReader files, ISourceReplacer sources, IPauser pauser, TimeProvider clock) : ISourceRefresher
{
    // Longer than the step of any file system's clock. The longest is that of FAT, two seconds.
    public static readonly TimeSpan Young = TimeSpan.FromSeconds(2);

    // A file that is gone for longer is deleted.
    public static readonly TimeSpan Gone = TimeSpan.FromSeconds(0.5);

    private static readonly TimeSpan Between = TimeSpan.FromMilliseconds(10);

    private readonly IFileStateReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly ISourceReplacer _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly IPauser _pauser = pauser ?? throw new ArgumentNullException(nameof(pauser));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public ProjectSources Refresh(ProjectSources sources, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Gone.FirstOrDefault(path => _files.Read(path) is not null) is { } back) throw new OtherSourcesException($"{back} is there again.");
        while (true)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var written = sources.States.Where(source => source.Value.IsYoung || _files.Read(source.Key) != source.Value.File).Select(static source => source.Key).ToHashSet();
            if (written.Count == 0) return sources;
            var before = written.ToDictionary(static path => path, path => Find(path, cancellationToken));
            if (Read(sources.Project, written) is { } read && before.All(file => _files.Read(file.Key) == file.Value))
            {
                // One with a time in the future as well: nobody knows when that is over.
                var states = sources.States.SetItems(before.Select(file => KeyValuePair.Create(file.Key, new SourceState(file.Value, now - file.Value.Written < Young))));
                return sources with { Project = HasSameTexts(sources.Project, read, written) ? sources.Project : read, States = states };
            }
            _pauser.Pause(Between, cancellationToken);
        }
    }

    private FileState Find(string path, CancellationToken cancellationToken)
    {
        for (var waited = TimeSpan.Zero; ; waited += Between)
        {
            if (_files.Read(path) is { } state) return state;
            if (waited >= Gone) throw new OtherSourcesException($"{path} is gone.");
            _pauser.Pause(Between, cancellationToken);
        }
    }

    private LoadedProject? Read(LoadedProject project, HashSet<string> written)
    {
        try
        {
            return _sources.Replace(project, written);
        }
        catch (FileNotFoundException)
        {
            // Deleted since its state was read, and most likely about to be written.
            return null;
        }
    }

    // The checksum goes into the symbols, and it is that of the bytes and not of the text alone.
    private static bool HasSameTexts(LoadedProject before, LoadedProject now, HashSet<string> written) =>
        Checksums(before, written).SequenceEqual(Checksums(now, written));

    private static IEnumerable<string> Checksums(LoadedProject project, HashSet<string> written) =>
        project.Sources.SyntaxTrees.Where(tree => written.Contains(tree.FilePath)).Select(static tree => Convert.ToHexString(tree.GetText().GetChecksum().AsSpan()));
}
