// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IPageHostSourceWriter
{
    /// <summary>Writes the entry a page's or Node.js host is bundled from. The request is already checked.</summary>
    string Write(PageHostEntryRequest request);
}
