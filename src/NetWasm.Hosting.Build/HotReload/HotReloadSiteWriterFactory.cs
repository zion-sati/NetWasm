// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

internal static class HotReloadSiteWriterFactory
{
    public static IHotReloadSiteWriter Create() => new HotReloadSiteWriter(
        new HotReloadProgramReader(), new SiteDigestCalculator(), [new HtmlPageRewriter(), new GeneratedModuleRewriter()],
        new HotReloadRecordFormatter(), new ChangedFileWriter());
}
