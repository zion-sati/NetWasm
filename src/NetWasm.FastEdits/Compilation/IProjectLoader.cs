// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.FastEdits.Compilation;

internal interface IProjectLoader
{
    // The project of these arguments of the C# compiler, which ran in this folder.
    LoadedProject Load(IReadOnlyList<string> arguments, string folder);
}
