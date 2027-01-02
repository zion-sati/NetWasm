// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// An open file that nobody else can open. On Linux and macOS it can be deleted all the same, and another process may then lock
/// the next one. So it has a write time that no other file gets: .NET reads the time of a locked file by its path, but nothing in
/// it. Where nothing locks files, as in some network folders, the next process gives the same file another time, and the older lock
/// is over.
/// </summary>
/// <param name="written">The time that the file was given. It is not read back from the file: where nothing locks files, that
/// could be the time of another process by then, and both would have the lock.</param>
internal sealed class FileLock(string path, FileStream file, DateTime written) : IFileLock
{
    // A file system may keep a coarser time than the one it is given. The coarsest is FAT, with two seconds.
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(2);

    private readonly string _path = path ?? throw new ArgumentNullException(nameof(path));
    private readonly FileStream _file = file ?? throw new ArgumentNullException(nameof(file));

    public bool Holds() => (File.GetLastWriteTimeUtc(_path) - written).Duration() <= Step;

    public void Dispose() => _file.Dispose();
}
