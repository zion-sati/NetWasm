// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;

namespace NetWasm.Runtime.Pack.Materialization;

internal interface IRuntimeToolStampReader
{
    // Tells one build of the tools from another that reports the same versions.
    string Read(IEnumerable<string> toolPaths);
}
