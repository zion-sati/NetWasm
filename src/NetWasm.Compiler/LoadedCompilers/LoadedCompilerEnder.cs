// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Asks a project's loaded compiler to end and waits, so that nothing writes the project's files beside the build. One that
/// does not answer is ended, but only if the process is the one the file names: any other is somebody else's.
/// </summary>
internal sealed class LoadedCompilerEnder(
    ILoadedCompilerNoteReader notes,
    IRunningProcessReader processes,
    ILoadedCompilerCaller caller,
    IProcessExitWaiter exits,
    IProcessEnder ender,
    IPipeFileLocator pipes,
    TimeProvider clock) : ILoadedCompilerEnder
{
    // It first finishes the files it writes.
    private static readonly TimeSpan Asked = TimeSpan.FromSeconds(10), Accepts = TimeSpan.FromSeconds(8), Answers = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Ended = TimeSpan.FromSeconds(5);

    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly ILoadedCompilerCaller _caller = caller ?? throw new ArgumentNullException(nameof(caller));
    private readonly IProcessExitWaiter _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly IProcessEnder _ender = ender ?? throw new ArgumentNullException(nameof(ender));
    private readonly IPipeFileLocator _pipes = pipes ?? throw new ArgumentNullException(nameof(pipes));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public RunningProcess? End(string notePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(notePath);
        if (_notes.Read(notePath) is not { } note) return null;
        // On Windows one that is ending may have no program to read any more while its files are still open.
        var ended = _processes.Read(note.Process.Id) is { } running
            ? !running.Is(note.Process) || Ends(note)
            : _exits.Wait(note.Process, Ended);
        if (!ended) return note.Process;
        File.Delete(notePath);
        // Only where one was killed: it deletes its own. Never a path from the file, whose name is checked to be 32 digits.
        if (_pipes.Locate(note.Name) is { } socket) File.Delete(socket);
        return null;
    }

    private bool Ends(LoadedCompilerNote note)
    {
        var start = _clock.GetTimestamp();
        var answer = _caller.Call(note, new(LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.End), Accepts, Answers);
        if (answer?.Kind == LoadedCompilerAnswerKind.Ending && _exits.Wait(note.Process, Asked - _clock.GetElapsedTime(start))) return true;
        _ender.End(note.Process);
        return _exits.Wait(note.Process, Ended);
    }
}
