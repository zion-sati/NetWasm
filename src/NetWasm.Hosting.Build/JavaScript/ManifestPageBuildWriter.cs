// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>For the general host: it finds the files in the deployment manifest, whose digest the module gives.</summary>
internal sealed class ManifestPageBuildWriter : IPageModuleBuildWriter
{
    private const string Name = "startup";

    public PageModuleBuild Write(PageModuleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var source = new StringBuilder();
        source.AppendLine($"const {Name} = Object.freeze({{");
        source.Append("  buildFingerprint: ").Append(BrowserHostSource.Json(request.BuildFingerprint)).AppendLine(",");
        source.Append("  manifestSha256: ").Append(BrowserHostSource.Json(request.ManifestSha256)).AppendLine(",");
        source.AppendLine("});");
        return new(source.ToString(), Name, [DeploymentFileNames.Manifest, .. request.StartupLoad?.DeploymentFiles ?? []]);
    }
}
