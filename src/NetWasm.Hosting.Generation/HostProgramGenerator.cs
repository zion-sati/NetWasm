// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public sealed class HostProgramGenerator : IHostProgramGenerator
{
    private readonly IUnsupportedHostFeatureFinder _unsupported;
    private readonly IHostProgramWriterFactory _programs;

    public HostProgramGenerator(IUnsupportedHostFeatureFinder unsupported, IHostProgramWriterFactory programs)
    {
        _unsupported = unsupported ?? throw new ArgumentNullException(nameof(unsupported));
        _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    }

    public GeneratedHostProgram Generate(JavaScriptHostRequest request, string helperFolder)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(helperFolder);
        return _unsupported.Find(request) is { } unsupported
            ? new(null, unsupported)
            : new(_programs.Create(request.Interop, helperFolder).Write(request), null);
    }
}
