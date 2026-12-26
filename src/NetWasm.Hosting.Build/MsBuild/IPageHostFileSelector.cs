// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.MsBuild;

internal interface IPageHostFileSelector
{
    /// <summary>Selects the published files (RelativePath, Role and Sha256) a generated host starts from.</summary>
    ImmutableArray<PageHostFile> Select(IEnumerable<ITaskItem> published);
}
