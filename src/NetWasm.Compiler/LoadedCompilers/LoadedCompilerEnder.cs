// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Asks a project's loaded compiler to end and waits, so that nothing writes the project's files beside the build. One that
/// does not answer is ended, but only if the process is the one the file names: any other is somebody else's. One that this user
/// may not ask or end, as it has other rights, ends by itself once its file is gone.
/// </summary>
internal sealed class LoadedCompilerEnder(
    ILoadedCompilerNoteFileReader files,
    ILoadedCompilerNoteFileDeleter deleter,
    ILoadedCompilerNoteFileRestorer restorer,
    IRunningProcessReader processes,
    ILoadedCompilerCaller caller,
    IProcessExitWaiter exits,
    IProcessEnder ender,
    IPipeFileLocator pipes,
    IPipeFinder others,
    TimeProvider clock) : ILoadedCompilerEnder
{
    // It first finishes the files it writes.
    private static readonly TimeSpan Asked = TimeSpan.FromSeconds(10), Accepts = TimeSpan.FromSeconds(8), Answers = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Ended = TimeSpan.FromSeconds(5);
    // It looks for its file every five seconds, and before each file it writes.
    private static readonly TimeSpan Moment = TimeSpan.FromSeconds(1), Notices = TimeSpan.FromSeconds(9);

    private readonly ILoadedCompilerNoteFileReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly ILoadedCompilerNoteFileDeleter _deleter = deleter ?? throw new ArgumentNullException(nameof(deleter));
    private readonly ILoadedCompilerNoteFileRestorer _restorer = restorer ?? throw new ArgumentNullException(nameof(restorer));
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly ILoadedCompilerCaller _caller = caller ?? throw new ArgumentNullException(nameof(caller));
    private readonly IProcessExitWaiter _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly IProcessEnder _ender = ender ?? throw new ArgumentNullException(nameof(ender));
    private readonly IPipeFileLocator _pipes = pipes ?? throw new ArgumentNullException(nameof(pipes));
    private readonly IPipeFinder _others = others ?? throw new ArgumentNullException(nameof(others));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public string? End(string notePath, Action<RunningProcess> waits)
    {
        ArgumentException.ThrowIfNullOrEmpty(notePath);
        ArgumentNullException.ThrowIfNull(waits);
        if (_files.Read(notePath) is not { } file) return null;
        if (file.Content is null) return $"{notePath} can't be read, so another compiler may be writing this project's files; end dotnet watch, or delete the file";
        if (file.Note is not { } note) return null;
        var running = _processes.Read(note.Process.Id);
        var isOurs = running?.IsCertainly(note.Process) == true;
        var hasEnded = isOurs && EndsWhenAsked(note);
        // Before one is killed: an nwc that waits for its answer then sees that it was taken over, and did not fail.
        if (!_deleter.Delete(notePath)) return $"{notePath} can't be deleted, so another compiler may be writing this project's files; end dotnet watch, and delete the file";
        if (isOurs && !hasEnded && !EndsWhenKilled(note))
        {
            _restorer.Restore(notePath, file);
            return $"process {note.Process.Id}, which compiles this project for dotnet watch, does not end; end dotnet watch or that process, and build again";
        }
        if (!isOurs && running?.MayBe(note.Process) == true && !EndsWithoutItsFile(note, waits))
        {
            _restorer.Restore(notePath, file);
            return $"process {note.Process.Id}, which compiles this project for dotnet watch with other rights, has not ended yet; build again, end dotnet watch, " +
                $"or delete {notePath}, after which the process ends by itself";
        }
        DeletePipe(note);
        return null;
    }

    // Only where one was killed: it deletes its own. Never a path from the file, whose name is checked to be 32 digits.
    private void DeletePipe(LoadedCompilerNote note)
    {
        if (_pipes.Locate(note.Name) is not { } socket) return;
        try
        {
            File.Delete(socket);
        }
        // Another user's, whose folder for temporary files this is too.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    // One of which nothing is known at the end is somebody else's, or writes nothing any more.
    private bool EndsWithoutItsFile(LoadedCompilerNote note, Action<RunningProcess> waits)
    {
        if (_exits.Wait(note.Process, Moment)) return true;
        waits(note.Process);
        return _exits.Wait(note.Process, Notices) || _processes.Read(note.Process.Id) is not { } running || !running.MayBe(note.Process) ||
            (running is { Started: null, Program: null } && !_others.IsThere(note.Name));
    }

    private bool EndsWhenAsked(LoadedCompilerNote note)
    {
        var start = _clock.GetTimestamp();
        var answer = _caller.Call(note, new(LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.End), Accepts, Answers);
        return answer?.Kind == LoadedCompilerAnswerKind.Ending && _exits.Wait(note.Process, Asked - _clock.GetElapsedTime(start));
    }

    private bool EndsWhenKilled(LoadedCompilerNote note)
    {
        _ender.End(note.Process);
        return _exits.Wait(note.Process, Ended);
    }
}
