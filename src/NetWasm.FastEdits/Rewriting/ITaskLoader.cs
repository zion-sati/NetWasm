// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;

namespace NetWasm.FastEdits.Rewriting;

internal interface ITaskLoader
{
    /// <summary>The library of a build's task, whatever name it has in itself.</summary>
    Assembly Load(string file);
}
