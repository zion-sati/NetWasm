// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.IO;
using System.Runtime.InteropServices.WebAssembly;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace System.Runtime.InteropServices.FileSystem;

// Opens a file as IFileOpener does, but waits on the event loop for a host that answers later. A cancelled open throws.
internal interface IWaitingFileOpener
{
    Task OpenAsync(FileOpening opening, CancellationToken cancellationToken);
}

// What to open and, once its task has ended, the outcome: an error, or the file and the length it had. The task has no value
// of a type of its own, whose generic code every program with such a file would carry.
internal sealed class FileOpening(
    string path, FileMode mode, FileAccess access, FileShare share, FileOptions options, long preallocationSize, bool needsLength)
{
    internal string Path { get; } = path;

    internal FileMode Mode { get; } = mode;

    internal FileAccess Access { get; } = access;

    internal FileShare Share { get; } = share;

    internal FileOptions Options { get; } = options;

    internal long PreallocationSize { get; } = preallocationSize;

    // Whether the caller uses the length, for which an opener may have to ask the host.
    internal bool NeedsLength { get; } = needsLength;

    internal FileSystemError Error { get; set; }

    internal long File { get; set; }

    internal long Length { get; set; }

    // The file's handle, once the last of the openers is done.
    internal SafeFileHandle? Handle { get; set; }
}
