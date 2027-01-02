// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.HotReload;

// A generated module that starts a program: a worker has no page to load the hot reload module, nor has a page a server renders.
internal sealed class GeneratedModuleRewriter : ISiteFileRewriter
{
    public string? Rewrite(HotReloadSiteFile file, string moduleSitePath)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (!file.StartsProgram) return null;
        // On the first line, so that every line keeps its number.
        var address = RelativeAddress.From(file.SitePath, moduleSitePath);
        return $"import \"{address}\"; {File.ReadAllText(file.SourcePath, Encoding.Latin1)}";
    }
}
