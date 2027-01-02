// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Threading;
using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Sessions;

/// <summary>
/// Opens the edits after a build only if nothing changed of what this process may have loaded: the C# compiler, MSBuild, generators,
/// analyzers and Avalonia's task.
/// </summary>
/// <param name="first">The build that this process was started with. Its folders are where it finds the C# compiler and MSBuild.</param>
internal sealed class LoadedCodeOpener(ISessionOpener sessions, IInputChecker inputs, IEditChecker loaded, SessionNote first) : ISessionOpener
{
    private readonly ISessionOpener _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
    private readonly IInputChecker _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly IEditChecker _loaded = loaded ?? throw new ArgumentNullException(nameof(loaded));
    // Of all builds so far. One that a build no longer uses is loaded all the same.
    private readonly Dictionary<string, FileState> _code = new((first ?? throw new ArgumentNullException(nameof(first))).Code);
    private readonly (string Compiler, string Build) _folders = (first.CompilerFolder, first.BuildFolder);

    public SessionState Open(SessionNote note, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(note);
        if ((note.CompilerFolder, note.BuildFolder) != _folders) throw new NewProcessException("The build has another C# compiler.");
        foreach (var (path, state) in note.Code)
        {
            if (!_code.TryAdd(path, state) && _code[path] != state) throw new NewProcessException($"The build has another {path}.");
        }
        _inputs.Check(note.Code);
        var opened = _sessions.Open(note, cancellationToken);
        _loaded.Check(opened, cancellationToken);
        return opened;
    }
}
