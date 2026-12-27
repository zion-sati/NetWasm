// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Serves the project where it was. If that was renamed and a copy took its place, the copy's file names this process too, which
/// would compile the renamed one. The client then gets no answer, and compiles by itself.
/// </summary>
internal sealed class ProjectRequestServer(IProjectFolderChecker folders, IRequestServer requests) : IRequestServer
{
    private readonly IProjectFolderChecker _folders = folders ?? throw new ArgumentNullException(nameof(folders));
    private readonly IRequestServer _requests = requests ?? throw new ArgumentNullException(nameof(requests));

    public bool Serve(Stream client, LoadedCompilerStart start, LoadedCompilerVersions versions)
    {
        ArgumentNullException.ThrowIfNull(start);
        return _folders.Check(start.Program.WorkingFolder) && _requests.Serve(client, start, versions);
    }
}
