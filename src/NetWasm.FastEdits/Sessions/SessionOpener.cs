// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Sessions;

/// <summary>
/// Compiles what the build compiled, and compares. So an unknown compiler, generator or step of the build makes the session's edits
/// slower and never wrong.
/// </summary>
internal sealed class SessionOpener(
    IInputChecker inputs,
    ICompilerArgumentReader arguments,
    IFileStateReader files,
    IProjectLoader projects,
    IGeneratorRunner generators,
    IAssemblyEmitter emitter,
    IBuiltAssemblyReader reader,
    TimeProvider clock) : ISessionOpener
{
    private readonly IInputChecker _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly ICompilerArgumentReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IFileStateReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IProjectLoader _projects = projects ?? throw new ArgumentNullException(nameof(projects));
    private readonly IGeneratorRunner _generators = generators ?? throw new ArgumentNullException(nameof(generators));
    private readonly IAssemblyEmitter _emitter = emitter ?? throw new ArgumentNullException(nameof(emitter));
    private readonly IBuiltAssemblyReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public SessionState Open(SessionNote note, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(note);
        var now = _clock.GetUtcNow().UtcDateTime;
        // From before anything is read: whatever is saved from here on is an edit, and differs from this.
        var states = Take(() => _arguments.Read([.. note.CompilerArguments], note.ProjectFolder)).SourceFiles.Select(static file => file.Path).Distinct().ToImmutableDictionary(static path => path, path => Find(path, note, now));
        try
        {
            var (project, output) = Compile(note, states, cancellationToken);
            var built = Take(() => _reader.Read(note, output, cancellationToken));
            return new(note.Build, note.Inputs.SetItems(note.Code), built.Result, built, note.XamlTask, new(project, states), output);
        }
        finally
        {
            // Whoever stopped this wants no answer.
            cancellationToken.ThrowIfCancellationRequested();
            // A comparison means nothing if a file changed since the build, so this failure counts before any other.
            CheckFiles(note, states);
        }
    }

    // The same assembly comes only from the same sources, since it has the digest of its symbols and they have those of the sources.
    // So the time of a source says nothing against it: one can be from the future, or be written by the build itself.
    private (LoadedProject Project, EmittedAssembly Output) Compile(SessionNote note, ImmutableDictionary<string, SourceState> states, CancellationToken cancellationToken)
    {
        try
        {
            var generated = _generators.Run(Take(() => _projects.Load(note.CompilerArguments, note.ProjectFolder)));
            var output = _emitter.Emit(generated, cancellationToken);
            var digest = Convert.ToHexStringLower(SHA256.HashData(output.Assembly.AsSpan()));
            return digest == note.CompilerOutput
                ? (generated.Project, output)
                : throw new NoFastEditsException($"The C# compiler of the build wrote another assembly. Its SHA-256 is {note.CompilerOutput}, and here it is {digest}.");
        }
        catch (NoFastEditsException) when (states.FirstOrDefault(state => state.Value.File.Written >= note.CompileStarted).Key is { } late)
        {
            throw new BuildNeededException($"{late} was saved while the build ran.");
        }
    }

    // What a build does not change must not ask for one: the session would start again after it, and ask for the next.
    private static T Take<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        catch (BuildNeededException reason)
        {
            throw new NoFastEditsException(reason.Message);
        }
    }

    private void CheckFiles(SessionNote note, ImmutableDictionary<string, SourceState> states)
    {
        // A clean or another build deletes the note.
        _inputs.Check(note.Build.Note);
        _inputs.Check(note.Inputs);
        foreach (var (path, state) in states)
        {
            if (_files.Read(path) != state.File) throw new BuildNeededException($"{path} was saved while the project was loaded.");
        }
    }

    private SourceState Find(string path, SessionNote note, DateTime now)
    {
        if (_files.Read(path) is not { } state) throw new BuildNeededException($"{path} is gone.");
        // The note was the last that the build wrote.
        if (state.Written <= now && !note.Build.Note.IsEmpty && note.Build.Note.Values.All(left => state.Written > left.Written)) throw new BuildNeededException($"{path} was saved since the build.");
        return new(state, now - state.Written < SourceRefresher.Young);
    }
}
