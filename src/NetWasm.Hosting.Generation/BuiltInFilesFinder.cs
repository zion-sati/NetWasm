// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>
/// The host's own files, for a program that uses the file system. One that only opens its own files, such as its type
/// names, needs less.
/// </summary>
public sealed class BuiltInFilesFinder : IHostFilesFinder
{
    private static readonly HostWasiState Files = new(
        FileSystemWasiFunctions.Files,
        new("createFileSystem(host, canonical, wasi)", [new("host-wasi-filesystem.mjs", "createFileSystem")]));

    public HostWasiState? Find(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.UsesFileSystem ? Files : null;
    }
}
