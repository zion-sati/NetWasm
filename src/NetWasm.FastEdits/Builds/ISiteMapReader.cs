// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.FastEdits.Builds;

internal interface ISiteMapReader
{
    /// <summary>The addresses of the files that the development server has.</summary>
    IEnumerable<string> Read(string path);
}
