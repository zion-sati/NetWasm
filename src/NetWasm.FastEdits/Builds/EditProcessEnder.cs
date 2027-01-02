// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;

namespace NetWasm.FastEdits.Builds;

/// <summary>Its program is the user's dotnet, which others share. So only a process that the note names by its start too is ended.</summary>
internal sealed class EditProcessEnder(IOwnFileReader files, IRunningProcessReader processes, IProcessEnder ender, IProcessExitWaiter exits) : IEditProcessEnder
{
    private const int Longest = 64 << 10;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private readonly IOwnFileReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly IProcessEnder _ender = ender ?? throw new ArgumentNullException(nameof(ender));
    private readonly IProcessExitWaiter _exits = exits ?? throw new ArgumentNullException(nameof(exits));

    public void End(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        if (Noted(folder) is not { } noted || _processes.Read(noted.Id)?.Is(noted) != true) return;
        _ender.End(noted);
        _exits.Wait(noted, Limit);
    }

    private RunningProcess? Noted(string folder)
    {
        if (_files.Read(Path.Combine(folder, EditProcessNames.Note), Longest) is not { } file) return null;
        try
        {
            return JsonSerializer.Deserialize(file.Content.AsSpan(), SessionNoteJsonContext.Default.RunningProcess);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
