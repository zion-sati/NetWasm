// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Several nwc may have waited for the loaded compiler, which takes one request at a time, while a build ended it. The first one to get
/// the lock deletes its file and writes its own at the end, so a later one finds that out and leaves the project to a new build. Without
/// the lock nobody knows who else writes, so nothing is written.
/// </summary>
internal sealed class ProjectTaker(IFileLocker locks, ITakeoverChecker takeovers, ILoadedCompilerNoteReader notes, IConsole console) : IProjectTaker
{
    public const string TakenOver = "another build of this project took over, or its obj folder was cleaned; build again";

    // Whoever has it compiles, which takes long for a large application, and its lock ends with its process.
    private static readonly TimeSpan Moment = TimeSpan.FromSeconds(2), Longest = TimeSpan.FromSeconds(60);

    private readonly IFileLocker _locks = locks ?? throw new ArgumentNullException(nameof(locks));
    private readonly ITakeoverChecker _takeovers = takeovers ?? throw new ArgumentNullException(nameof(takeovers));
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));

    // Beside the file of the loaded compiler, the one place that every build of the project knows.
    public static string LockOf(string notePath) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(notePath))!, EditCliCommand.LockName);

    public IDisposable Take(LoadedCompilerNote? asked, bool tookRequest, string notePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(notePath);
        var path = LockOf(notePath);
        var taken = Lock(path) ?? throw Error($"{path} can't be locked, so another build may be writing this project's files; build again");
        try
        {
            return asked is not null && (tookRequest ? _takeovers.IsTakenOver(asked, notePath) : HasAnother(asked, notePath)) ? throw Error(TakenOver) : taken;
        }
        catch
        {
            taken.Dispose();
            throw;
        }
    }

    public static CompilerException Error(string reason) => new(new CompilerDiagnostic(DiagnosticCode.HostFailure, reason));

    // One that did not take the request may still serve another nwc, or have ended for a reason of its own. So it is not ended here, and
    // nothing is said of a file that is gone.
    private bool HasAnother(LoadedCompilerNote asked, string notePath) => _notes.Read(notePath) is { } note && note != asked;

    private IFileLock? Lock(string path)
    {
        try
        {
            if (_locks.Lock(path, Moment) is { } taken) return taken;
            _console.WriteLine("NetWasm: Waiting for another compile of this project to end...");
            return _locks.Lock(path, Longest - Moment);
        }
        // Nobody merely has it, so another build alone doesn't help. Windows doesn't say so: there it ends as one that another has.
        catch (UnauthorizedAccessException)
        {
            throw Error($"{path} can't be opened. It may belong to another user, as after a build with sudo. If no other build of this " +
                "project runs, delete it, and build again");
        }
        // Its folder is gone.
        catch (IOException)
        {
            return null;
        }
    }
}
