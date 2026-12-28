// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.FastEdits.Builds;

internal interface IInputNoter
{
    /// <summary>Adds the files that the note does not have yet.</summary>
    /// <param name="read">When the build began to read them. Null if it has not yet.</param>
    InputsNote Note(InputsNote note, IEnumerable<string> paths, DateTime? read);
}
