// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Placing;

internal interface IEditPlacementPlanner
{
    // What nwc wrote into this folder, as a build would place it. Changes nothing. Fails with a BuildNeededException if a build
    // would do more for this edit.
    EditPlacement Plan(string folder, EditSite site);
}
