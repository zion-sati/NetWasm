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
    ILastMemoryWriter last,
    IEndingConditionFactory endings,
    ILoadedCompilerNoteReader notes,
    IEndReasonWriter reasons,
    IUnhandledFailureWatcher failures,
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
    private readonly ILastMemoryWriter _last = last ?? throw new ArgumentNullException(nameof(last));
    private readonly IEndingConditionFactory _endings = endings ?? throw new ArgumentNullException(nameof(endings));
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IEndReasonWriter _reasons = reasons ?? throw new ArgumentNullException(nameof(reasons));
    private readonly IUnhandledFailureWatcher _failures = failures ?? throw new ArgumentNullException(nameof(failures));
    private readonly IFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));

    public string Name => Argument;

    public FrozenSet<string> Options => [];

    public int Run(NwcArguments arguments)
    {
        if (JsonSerializer.Deserialize(_input().ReadToEnd(), LoadedCompilerStartJsonContext.Default.LoadedCompilerStart) is not { } start) return 1;
        // Its output goes nowhere. It leaves its file, so that whoever waits for its answer sees that no other build took the project over.
        void Tell(Exception exception)
        {
            if (HasTheProject(start)) _reasons.Write(start.NotePath, $"it failed with {exception}");
        }

        string? reason;
        using var watched = _failures.Watch(Tell);
        try
        {
            reason = Stay(start);
        }
        // Also of the work that comes after an answer. The answer stays good.
        catch (Exception exception)
        {
            Tell(exception);
            throw;
        }
        // Whoever has the project's file now keeps it.
        if (!HasTheProject(start)) return 0;
        if (reason is not null) _reasons.Write(start.NotePath, reason);
        // It may end because this was too much for the machine.
        _last.Write(start.NotePath);
        _files.Delete(start.NotePath);
        return 0;
    }

    private bool HasTheProject(LoadedCompilerStart start) => _notes.Read(start.NotePath)?.Name == start.Name;

    // Why it ends, where the next build tells it.
    private string? Stay(LoadedCompilerStart start)
    {
        using var listener = _listeners.Create(start.Name);
        var arguments = _arguments.Read(start.Arguments, CompileCliOptions.Names);
        var versions = _versions.Read(start.Program, arguments);
        var endings = _endings.Create(start);
        var hasServed = false;
        while (true)
        {
            _ahead.Read(arguments);
            // With what the next edit needs. It may be killed before it ends.
            if (hasServed) _last.Write(start.NotePath);
            hasServed = false;
            using (var client = listener.Accept(Look))
            {
                if (client is null)
                {
                    if (endings.FirstOrDefault(static ending => ending.Holds()) is { } ending) return ending.Reason;
                    continue;
                }
                // Whoever asked has its reasons.
                if (!_requests.Serve(client, start, versions)) return null;
            }
            endings = _endings.Create(start);
            while (_work.Steps.TryDequeue(out var step)) step();
            _memory.Release();
            hasServed = true;
        }
    }
}
