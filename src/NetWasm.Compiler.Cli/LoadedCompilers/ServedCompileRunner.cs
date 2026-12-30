// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class ServedCompileRunner(IHeldCompileTaker held, HeldCompileSlot slot, WorkAfterAnswer work,
    Func<string[], IProjectFilesGuard, ServedCompile, ServedCompileOutcome> compile) : IServedCompileRunner
{
    private readonly IHeldCompileTaker _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly HeldCompileSlot _slot = slot ?? throw new ArgumentNullException(nameof(slot));
    private readonly WorkAfterAnswer _work = work ?? throw new ArgumentNullException(nameof(work));
    private readonly Func<string[], IProjectFilesGuard, ServedCompile, ServedCompileOutcome> _compile = compile ?? throw new ArgumentNullException(nameof(compile));

    public ImmutableArray<string>? Run(ImmutableArray<string> arguments, LoadedCompilerRequest request, IProjectFilesGuard guard)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(guard);
        try
        {
            var outcome = _compile(["-nologo", .. arguments, .. LoadedCompilerOptions.OfTheRequest(request)], guard, new(_held.Take(), _slot, _work, ReportsProgress: request.Edit is null));
            if (outcome.ExitCode == 0) return [.. outcome.Lines];
        }
        // The asking nwc finds the same error and shows it.
        catch (Exception exception) when (exception is CompilerException or FullCompileNeededException)
        {
        }
        // Whoever asked for an edit may give it up, as after another save, and delete its folder at any time: a file is then gone, locked or
        // cut short. A build finds any other reason again, and shows it.
        catch (Exception exception) when (request.Edit is not null && exception is IOException or UnauthorizedAccessException or BadImageFormatException)
        {
        }
        // The asking nwc writes the files now, and nothing of this compile comes after them.
        _work.Steps.Clear();
        // Nothing comes after an edit. The last compile is still the one before it, and is read again for the next.
        if (request.Edit is not null) _slot.Read = null;
        return null;
    }
}
