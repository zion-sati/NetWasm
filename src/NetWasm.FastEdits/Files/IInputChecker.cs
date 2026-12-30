// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.FastEdits.Files;

internal interface IInputChecker
{
    // Fails with a BuildNeededException if one of these is not as it was. They are all that a build reads besides C# sources, and what it looks for and did not find.
    void Check(IReadOnlyDictionary<string, FileState> inputs);
}
