// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Notices a loaded compiler that does not answer, which is ended then, and one that is gone and still has its file: it did not end as
/// one does, and may not have had the time to say why. Once its development server is gone too, both ended with `dotnet watch`.
/// </summary>
internal sealed class LostCompilerNoticer(ILoadedCompilerAsker asker, ILoadedCompilerNoteReader notes, IRunningProcessReader processes, IDevelopmentServerFinder servers,
    IEndReasonWriter reasons) : ILoadedCompilerAsker
{
    public const string Reason = "it was gone without a reason, so something outside NetWasm may have ended it";

    private readonly ILoadedCompilerAsker _asker = asker ?? throw new ArgumentNullException(nameof(asker));
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly IDevelopmentServerFinder _servers = servers ?? throw new ArgumentNullException(nameof(servers));
    private readonly IEndReasonWriter _reasons = reasons ?? throw new ArgumentNullException(nameof(reasons));

    public LoadedCompilerReply Ask(NwcArguments arguments, string notePath)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        // It may also end while it is asked.
        var reply = _asker.Ask(arguments, notePath);
        if (IsLost(notePath))
        {
            if (_servers.Runs(LoadedCompilerOptions.ServerOf(arguments))) _reasons.Write(notePath, Reason);
        }
        else if (reply is { Answer: null, Asked: not null } && LoadedCompilerOptions.MayServe(arguments)) _reasons.Write(notePath, EndReason.NoAnswer);
        return reply;
    }

    private bool IsLost(string notePath) => _notes.Read(notePath) is { } note && _processes.Read(note.Process.Id)?.MayBe(note.Process) != true;
}
