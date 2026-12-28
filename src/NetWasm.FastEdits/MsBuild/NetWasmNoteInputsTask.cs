// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Build.Framework;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;
using MsBuildTask = Microsoft.Build.Utilities.Task;

namespace NetWasm.FastEdits.MsBuild;

/// <summary>
/// Notes files that this build will read, as they are before it does. A build does so more than once, as it gets to know them.
/// Whatever goes wrong here costs only the fast edits.
/// </summary>
public sealed class NetWasmNoteInputsTask : MsBuildTask
{
    private readonly IInputNoter _inputs;
    private readonly TimeProvider _clock;

    public NetWasmNoteInputsTask()
        : this(new InputNoter(new FileStateReader(), new FileDigester(), TimeProvider.System), TimeProvider.System)
    {
    }

    internal NetWasmNoteInputsTask(IInputNoter inputs, TimeProvider clock)
    {
        _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    [Required]
    public string NotePath { get; set; } = "";

    /// <summary>Whether this build has noted nothing yet. Later it adds to its note, and there is nothing to add to if that is gone: a file may have changed since the build read it.</summary>
    public bool IsFirst { get; set; }

    /// <summary>What <see cref="NetWasmEndEditsTask"/> gave this build.</summary>
    [Required]
    public string Identity { get; set; } = "";

    [Required]
    public string ProjectDirectory { get; set; } = "";

    /// <summary>The project's obj.</summary>
    [Required]
    public string OwnFolder { get; set; } = "";

    /// <summary>The files of the project itself, which MSBuild has read already.</summary>
    public ITaskItem[] Projects { get; set; } = [];

    /// <summary>The ticks of the UTC time at which MSBuild read them.</summary>
    [Required]
    public string Evaluated { get; set; } = "";

    [Required]
    public ITaskItem[] Files { get; set; } = [];

    /// <summary>Why there is no note, or empty.</summary>
    [Output]
    public string Failure { get; private set; } = "";

    public override bool Execute()
    {
        try
        {
            var note = IsFirst ? new(Identity, _clock.GetUtcNow().UtcDateTime, Full(OwnFolder), ImmutableDictionary<string, NotedInput>.Empty) : Noted();
            note = _inputs.Note(note, Projects.Select(Full), new(long.Parse(Evaluated, CultureInfo.InvariantCulture), DateTimeKind.Utc));
            note = _inputs.Note(note, Files.Select(Full), read: null);
            File.Delete(NotePath);
            OwnFileReplacer.Replace(NotePath, JsonSerializer.SerializeToUtf8Bytes(note, SessionNoteJsonContext.Default.InputsNote));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or JsonException)
        {
            Failure = failure.Message;
        }
        return true;
    }

    private InputsNote Noted() => BuildNoteReader.Read(NotePath, SessionNoteJsonContext.Default.InputsNote) is var note && note.Build == Identity
        ? note
        : throw new JsonException($"{NotePath} is of another build.");

    private string Full(ITaskItem file) => Full(file.ItemSpec);

    // MSBuild keeps the current folder at the project's.
    private string Full(string path) => Path.GetFullPath(path, Path.GetFullPath(ProjectDirectory));
}
