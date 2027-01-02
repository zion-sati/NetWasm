// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Checks;

/// <summary>
/// A build loads its generators, analyzers and Avalonia's task anew, and this process keeps them. It starts anew if one of them
/// changes, which it can only see of a file that the build noted. Code can load others by itself. This notices it, and does not prevent it.
/// </summary>
/// <param name="before">What the process had before it loaded anything for the project, such as a library that the system gives to every process.</param>
/// <param name="dotnet">Where the .NET is that runs this process.</param>
/// <param name="program">This program's own folder.</param>
/// <param name="system">The folders with the libraries of the system.</param>
internal sealed class LoadedCodeChecker(ILoadedCodeReader code, IFileStateReader files, IArtifactPathResolver paths, LoadedCode before, string dotnet, string program, ImmutableArray<string> system) : IEditChecker
{
    private readonly ILoadedCodeReader _code = code ?? throw new ArgumentNullException(nameof(code));
    private readonly IFileStateReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IArtifactPathResolver _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly LoadedCode _before = before ?? throw new ArgumentNullException(nameof(before));
    // Not the folder of the SDK, where analyzers are.
    private readonly ImmutableArray<string> _own = [Path.Combine(dotnet, "shared"), Path.Combine(dotnet, "host"), program];

    public void Check(SessionState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        var loaded = _code.Read();
        if (loaded.Unknown.Except(_before.Unknown).FirstOrDefault() is { } name) throw Refuse($"{name} without a file");
        foreach (var file in loaded.Assemblies.Except(_before.Assemblies))
        {
            if (!state.Inputs.ContainsKey(file) && !IsOwn(file)) throw Refuse(file);
        }
        foreach (var file in loaded.Modules.Except(_before.Modules))
        {
            if (!IsIn(system, file) && !IsNoted(file) && !IsOwn(file) && _paths.Resolve(Path.GetDirectoryName(file)!) != _paths.Resolve(dotnet)) throw Refuse(file);
        }

        // The system tells the file behind a link, and the build may have noted the link.
        bool IsNoted(string file) => state.Inputs.ContainsKey(file)
            || _files.Read(file) is { } found && state.Inputs.Any(noted => noted.Value == found && Path.GetFileName(noted.Key) == Path.GetFileName(file));
    }

    // .NET names a file as it was asked for it, and the system may name the one behind a link.
    private bool IsOwn(string file) => IsIn(_own, file) || IsIn([.. _own.Select(folder => _paths.Resolve(folder))], _paths.Resolve(file));

    private static NoFastEditsException Refuse(string code) => new($"A generator, an analyzer or a build task loads {code}, which the build does not name.");

    private static bool IsIn(ImmutableArray<string> folders, string file) => folders.Any(folder => file.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal));
}
