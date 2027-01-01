// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Collections.Frozen;
using System.Collections.Immutable;
using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.MsBuild;

internal sealed class PageHostFileSelector : IPageHostFileSelector
{
    private static readonly FrozenDictionary<string, string> Kinds = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["application"] = "program",
        ["type-symbols"] = "type-names",
        ["type-names"] = "type-names",
        ["method-symbols"] = "stack-trace-names",
        ["timezone-data"] = "time-zones",
        ["lazy-piece"] = PageHostFile.LazyPiece,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public ImmutableArray<PageHostFile> Select(IEnumerable<ITaskItem> published)
    {
        ArgumentNullException.ThrowIfNull(published);
        var files = ImmutableArray.CreateBuilder<PageHostFile>();
        foreach (var item in published)
        {
            if (!Kinds.TryGetValue(JavaScriptExportItems.RequiredMetadata(item, "Role"), out var kind)) continue;
            files.Add(new(JavaScriptExportItems.RequiredMetadata(item, "RelativePath"), kind,
                JavaScriptExportItems.RequiredMetadata(item, "Sha256"),
                long.Parse(JavaScriptExportItems.RequiredMetadata(item, "Size"), CultureInfo.InvariantCulture)));
        }
        return files.ToImmutable();
    }
}
