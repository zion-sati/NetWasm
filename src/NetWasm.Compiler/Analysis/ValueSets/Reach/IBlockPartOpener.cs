// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IBlockPartOpener
{
    // What the part adds joins the flow.
    void Open(ValueBlockPart part);
}
