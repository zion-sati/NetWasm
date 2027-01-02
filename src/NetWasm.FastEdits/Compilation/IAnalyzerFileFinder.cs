// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;

namespace NetWasm.FastEdits.Compilation;

internal interface IAnalyzerFileFinder
{
    // The file that a generator or an analyzer in the folder gets for the name, or null.
    string? Find(AssemblyName name, string folder);
}
