// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.IO;
using System.Runtime.InteropServices.Concurrency;
using System.Runtime.InteropServices.WebAssembly;
using System.Threading;
using System.Threading.Tasks;

namespace System.Runtime.InteropServices.FileSystem;

// .NET reports a missing file and a missing directory of it by different exceptions. A file whose directory is missing is
// NotDirectory here, so the exception needs no other question to the host.
internal sealed class ParentCheckingFileOpener(
    IWaitingFileOpener opener, IWasiPathResolver paths, IWasiStatAtStarter statAt, ISubtaskStateWaiter subtasks) : IWaitingFileOpener
{
    private readonly IWaitingFileOpener _opener = opener ?? throw new ArgumentNullException(nameof(opener));
    private readonly IWasiPathResolver _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IWasiStatAtStarter _statAt = statAt ?? throw new ArgumentNullException(nameof(statAt));
    private readonly ISubtaskStateWaiter _subtasks = subtasks ?? throw new ArgumentNullException(nameof(subtasks));

    public async Task OpenAsync(FileOpening opening, CancellationToken cancellationToken)
    {
        await _opener.OpenAsync(opening, cancellationToken).ConfigureAwait(false);
        if (opening.Error != FileSystemError.NotFound)
        {
            return;
        }

        opening.Error = FileSystemError.NotDirectory;
        if (Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(opening.Path)) is not { } parent)
        {
            return;
        }

        var resolved = _paths.Resolve(parent);
        if (resolved.Kind == WasiPathKind.Mapped)
        {
            var stat = _statAt.Start(resolved.Directory, resolved.Relative);
            var state = await _subtasks.WaitAsync(stat.Status, cancellationToken).ConfigureAwait(false);
            using (stat)
            {
                SubtaskStateWaiter.ThrowUnlessReturned(state, cancellationToken);
                if (stat.Read(out var status) == FileSystemError.None && status.Kind == FileSystemEntryKind.Directory)
                {
                    opening.Error = FileSystemError.NotFound;
                }
            }
        }
        else if (resolved.Kind == WasiPathKind.Ancestor)
        {
            opening.Error = FileSystemError.NotFound;
        }
    }
}
