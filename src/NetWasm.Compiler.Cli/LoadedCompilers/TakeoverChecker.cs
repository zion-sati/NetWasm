// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Looks at the file of a loaded compiler that took a request and gave no answer. One that fails or is killed leaves it, and one
/// that ends for a reason of its own answers first. So if the file is gone or another's, a build that writes the same files took
/// over. Two builds can find it still there, so a build looks again once it has the lock.
/// </summary>
internal sealed class TakeoverChecker(IProcessExitWaiter exits, IProcessEnder ender, ILoadedCompilerNoteFileReader files, IEndReasonWriter reasons) : ITakeoverChecker
{
    private static readonly TimeSpan Ends = TimeSpan.FromSeconds(5);

    private readonly IProcessExitWaiter _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly IProcessEnder _ender = ender ?? throw new ArgumentNullException(nameof(ender));
    private readonly ILoadedCompilerNoteFileReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IEndReasonWriter _reasons = reasons ?? throw new ArgumentNullException(nameof(reasons));

    public bool IsTakenOver(LoadedCompilerNote asked, string notePath)
    {
        ArgumentNullException.ThrowIfNull(asked);
        // Its pipe closes before it has ended, and one that is stuck does not end at all. While it runs it may still write.
        if (!_exits.Wait(asked.Process, Ends))
        {
            _reasons.Write(notePath, EndReason.NoAnswer);
            _ender.End(asked.Process);
            _exits.Wait(asked.Process, Ends);
        }
        // Of a file that can't be read nobody knows. The compile that comes next stops there.
        return _files.Read(notePath) is not { } file || (file.Content is not null && file.Note != asked);
    }
}
