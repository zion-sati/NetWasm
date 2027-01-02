// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Edits;

internal enum EditOutcome
{
    // No text changed since the last edit, as when a file is saved again as it was.
    Nothing,

    // The page has it.
    Placed,

    // It has an error, and the page stays as it is.
    Held,

    // The page runs just this already, as after an edit that was undone.
    Shown,
}
