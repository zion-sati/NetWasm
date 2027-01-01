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
    private readonly IHostProgramGenerator _programs;
    private readonly IByteArtifactWriter _files;

    public HostProgramFileWriter(
        IHostInteropManifestReader manifests,
        IHostModuleReader modules,
        IHostProgramGenerator programs,
        IByteArtifactWriter files)
    {
        _manifests = manifests ?? throw new ArgumentNullException(nameof(manifests));
        _modules = modules ?? throw new ArgumentNullException(nameof(modules));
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
            NeverCollects = request.NeverCollects,
            RelaxedSimd = request.RelaxedSimd,
            ServedInterfaces = request.ServedInterfaces,
            UsesAdapter = request.UsesAdapter,
        };
        var program = _programs.Generate(host, request.HelperFolder);
        if (program.Source is null) return new(program.Unsupported, false);
        _files.Write(request.OutputPath, Encoding.UTF8.GetBytes(program.Source));
        return new(null, host.MountsFiles) { ReadsSymbols = host.ReadsSymbols };
    }
}
