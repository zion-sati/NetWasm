// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IPageModuleBuildWriter
{
    /// <summary>Writes what the module tells its host about the build. The request is already checked.</summary>
    PageModuleBuild Write(PageModuleRequest request);
}
