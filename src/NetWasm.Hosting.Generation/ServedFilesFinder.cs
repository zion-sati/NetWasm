// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>The app's own files. The program reads its own, such as its type names, beside them.</summary>
public sealed class ServedFilesFinder : IHostFilesFinder
{
    private readonly IServedFunctionCalleeWriter _callees;

    public ServedFilesFinder(IServedFunctionCalleeWriter callees) =>
        _callees = callees ?? throw new ArgumentNullException(nameof(callees));

    public HostWasiState? Find(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.FindServed(FileSystemWasiFunctions.Preopens) is not { } served) return null;
        var directories = _callees.Write(served, "getDirectories");
        return new(
            FileSystemWasiFunctions.Files,
            new($"createServedFiles(host, canonical, waits, {directories.Code}, wasi.files)",
                [new("host-served-files.mjs", "createServedFiles"), .. directories.Helpers]))
        {
            Needs = HostWasiStates.Waits,
        };
    }
}
