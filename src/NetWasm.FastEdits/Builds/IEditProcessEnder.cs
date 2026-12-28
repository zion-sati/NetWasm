// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Builds;

internal interface IEditProcessEnder
{
    /// <summary>Ends the process that makes the edits of this folder, and its nwc. One that ended already is fine.</summary>
    void End(string folder);
}
