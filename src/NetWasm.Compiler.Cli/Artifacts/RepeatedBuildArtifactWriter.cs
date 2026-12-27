// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.Artifacts;

// An edit that changes no code gives the build there already is. Its patch and its file then stay as they are: a program that
// runs the build before it may still be about to take them.
internal sealed class RepeatedBuildArtifactWriter(
    IHotReloadBuildFileReader builds, ICompilerArtifactWriter repeated, ICompilerArtifactWriter next) : ICompilerArtifactWriter
{
    private readonly IHotReloadBuildFileReader _builds = builds ?? throw new ArgumentNullException(nameof(builds));
    private readonly ICompilerArtifactWriter _repeated = repeated ?? throw new ArgumentNullException(nameof(repeated));
    private readonly ICompilerArtifactWriter _next = next ?? throw new ArgumentNullException(nameof(next));

    public void Write(CompilerArtifactWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var repeats = request.Compilation.HotReloadBuild is { } build && _builds.Read(request.CoreModulePath) is { } last &&
            (last.Build, last.Module) == (build.Id, request.Compilation.LoadPatch?.Base ?? build.Id);
        (repeats ? _repeated : _next).Write(request);
    }
}
