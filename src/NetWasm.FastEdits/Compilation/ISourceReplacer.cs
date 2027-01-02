// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.FastEdits.Compilation;

internal interface ISourceReplacer
{
    // The project with these sources as they are now.
    LoadedProject Replace(LoadedProject project, IReadOnlySet<string> paths);
}
