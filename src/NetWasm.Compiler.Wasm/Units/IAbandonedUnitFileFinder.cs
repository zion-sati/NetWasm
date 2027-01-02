// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IAbandonedUnitFileFinder
{
    // The files a compile that was stopped had begun to write, and no process will finish.
    IReadOnlyCollection<string> Find(string directory);
}
