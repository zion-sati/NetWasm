// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Hosting;

namespace NetWasm.FastEdits.Builds;

internal sealed class BuildStarter(IFileLocker locks, IEditProcessEnder processes, IEditFolderCleaner edits) : IBuildStarter
{
    // An edit of the largest application takes less than half of it.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan AfterItsEnd = TimeSpan.FromSeconds(1);

    private readonly IFileLocker _locks = locks ?? throw new ArgumentNullException(nameof(locks));
    private readonly IEditProcessEnder _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly IEditFolderCleaner _edits = edits ?? throw new ArgumentNullException(nameof(edits));

    public string Start(string folder, string output)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentException.ThrowIfNullOrEmpty(output);
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
        else Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var note = Path.Combine(folder, SessionNoteReader.FileName);
        // An edit that has the lock looks for it before it places anything.
        File.Delete(note);
        using var edit = LockEdits(folder);
        // The nwc of an edit goes on without the process that started it.
        var path = Path.Combine(folder, EditLockNames.Nwc);
        using var nwc = Lock(path, Limit) ?? throw Refuse(path, null);
        // A build that ended meanwhile wrote it again.
        File.Delete(note);
        foreach (var mark in Directory.GetFiles(folder, "*" + BuildMark.Extension)) File.Delete(mark);
        // A source may be back with its old time. Then no step is newer than what it reads, and the page would keep the edit. The
        // edits go last, so that a build that is stopped here leaves the next one the same to do.
        if (Directory.GetDirectories(folder).Any(static path => EditFolderName.Is(Path.GetFileName(path)))) Delete(output);
        _edits.Clean(folder, but: null);
        var identity = RandomNumberGenerator.GetHexString(EditFolderName.Length, lowercase: true);
        OwnFileWriter.Write(Path.Combine(folder, BuildMark.Name(identity)), []);
        return identity;
    }

    // Its folder may be gone, as after a clean that was stopped half way or by hand.
    private static void Delete(string output)
    {
        try
        {
            File.Delete(output);
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    private IFileLock LockEdits(string folder)
    {
        var path = Path.Combine(folder, EditLockNames.Edit);
        if (Lock(path, Limit) is { } taken) return taken;
        _processes.End(folder);
        return Lock(path, AfterItsEnd) ?? throw Refuse(path, null);
    }

    private IFileLock? Lock(string path, TimeSpan limit)
    {
        try
        {
            return _locks.Lock(path, limit);
        }
        catch (UnauthorizedAccessException refusal)
        {
            // Of another user, whose edit may be running.
            throw Refuse(path, refusal);
        }
    }

    private static IOException Refuse(string path, Exception? refusal) =>
        new($"{path} can't be locked, so an edit may still be writing this project's files; end dotnet watch and build again, or delete the file", refusal);
}
