// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal static class DeploymentFileNames
{
    public const string Manifest = "deployment.json";
    // The files a page or worker of a hot-reload build opens: the newest build's.
    public const string Startup = "startup.json";
}
