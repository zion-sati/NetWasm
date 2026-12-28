// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.FastEdits.Builds;

internal interface ICodeFileFinder
{
    /// <summary>All that may be loaded as code: these assemblies with what they may bring, the C# compiler, and what tasks need of MSBuild.</summary>
    IEnumerable<string> Find(IEnumerable<string> assemblies, string compilerFolder, string buildFolder);
}
