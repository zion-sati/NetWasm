// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal static class DeploymentFileNames
{
    public const string Manifest = "deployment.json";
    // What a page or worker of a hot-reload build opens: the newest build's files, or for the general host
    // its fingerprint and its manifest's digest.
    public const string Startup = "startup.json";
}
