// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Linq;
using System.IO;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// The loaded compiler of one project: an nwc that stays, started by the nwc of a build (LoadedCompilerStarter). It answers
/// until something ends it (IEndingCondition), a request among them.
/// </summary>
internal sealed class LoadedCompilerCliCommand(
    Func<TextReader> input,
    INwcArgumentReader arguments,
    ILoadedCompilerVersionReader versions,
    IConnectionListenerFactory listeners,
    IRequestServer requests,
    WorkAfterAnswer work,
    IAheadReader ahead,
    IUnusedMemoryReleaser memory,
    IEndingConditionFactory endings,
    ILoadedCompilerNoteReader notes,
    IFileDeleter files) : ICompilerCliCommand
{
    public const string Argument = "stay";

    // How often it looks whether it has to end.
    private static readonly TimeSpan Look = TimeSpan.FromSeconds(5);

    private readonly Func<TextReader> _input = input ?? throw new ArgumentNullException(nameof(input));
    private readonly INwcArgumentReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly ILoadedCompilerVersionReader _versions = versions ?? throw new ArgumentNullException(nameof(versions));
    private readonly IConnectionListenerFactory _listeners = listeners ?? throw new ArgumentNullException(nameof(listeners));
    private readonly IRequestServer _requests = requests ?? throw new ArgumentNullException(nameof(requests));
    private readonly WorkAfterAnswer _work = work ?? throw new ArgumentNullException(nameof(work));
    private readonly IAheadReader _ahead = ahead ?? throw new ArgumentNullException(nameof(ahead));
    private readonly IUnusedMemoryReleaser _memory = memory ?? throw new ArgumentNullException(nameof(memory));
    private readonly IEndingConditionFactory _endings = endings ?? throw new ArgumentNullException(nameof(endings));
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));

    public string Name => Argument;

    public FrozenSet<string> Options => [];

    public int Run(NwcArguments arguments)
    {
        if (JsonSerializer.Deserialize(_input().ReadToEnd(), LoadedCompilerStartJsonContext.Default.LoadedCompilerStart) is not { } start) return 1;
        // One that fails leaves its file, so that whoever waits for its answer sees that no other build took the project over.
        Stay(start);
        // Whoever has the project's file now keeps it.
        if (_notes.Read(start.NotePath)?.Name == start.Name) _files.Delete(start.NotePath);
        return 0;
    }

    private void Stay(LoadedCompilerStart start)
    {
        using var listener = _listeners.Create(start.Name);
        var arguments = _arguments.Read(start.Arguments, CompileCliOptions.Names);
        var versions = _versions.Read(start.Program, arguments);
        var endings = _endings.Create(start);
        while (true)
        {
            _ahead.Read(arguments);
            using (var client = listener.Accept(Look))
            {
                if (client is null)
                {
                    if (endings.Any(static ending => ending.Holds())) return;
                    continue;
                }
                if (!_requests.Serve(client, start, versions)) return;
            }
            endings = _endings.Create(start);
            while (_work.Steps.TryDequeue(out var step)) step();
            _memory.Release();
        }
    }
}
