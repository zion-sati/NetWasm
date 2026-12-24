// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.JavaScriptHosts;

internal sealed class HostProgramFileWriter : IHostProgramFileWriter
{
    private readonly IHostInteropManifestReader _manifests;
    private readonly IHostModuleReader _modules;
    private readonly IUnsupportedHostFeatureFinder _unsupported;
    private readonly IHostProgramWriterFactory _programs;
    private readonly IByteArtifactWriter _files;

    public HostProgramFileWriter(
        IHostInteropManifestReader manifests,
        IHostModuleReader modules,
        IUnsupportedHostFeatureFinder unsupported,
        IHostProgramWriterFactory programs,
        IByteArtifactWriter files)
    {
        _manifests = manifests ?? throw new ArgumentNullException(nameof(manifests));
        _modules = modules ?? throw new ArgumentNullException(nameof(modules));
        _unsupported = unsupported ?? throw new ArgumentNullException(nameof(unsupported));
        _programs = programs ?? throw new ArgumentNullException(nameof(programs));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    public HostProgramResult Write(HostProgramRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_modules.Read(request.ModulePath) is not { } module) return new("the program's module has types the build cannot read", false);
        var interop = _manifests.Read(request.InteropManifestPath, request.Target);
        var host = new JavaScriptHostRequest(interop, module.Imports, module.InterfaceId)
        {
            Command = request.IsCommand ? new(module.HasAsynchronousMain) : null,
            Grants = request.Grants,
            ServedInterfaces = request.ServedInterfaces,
            UsesAdapter = request.UsesAdapter,
        };
        if (_unsupported.Find(host) is { } unsupported) return new(unsupported, false);
        _files.Write(request.OutputPath, Encoding.UTF8.GetBytes(_programs.Create(interop, request.HelperFolder).Write(host)));
        return new(null, host.MountsFiles);
    }
}
