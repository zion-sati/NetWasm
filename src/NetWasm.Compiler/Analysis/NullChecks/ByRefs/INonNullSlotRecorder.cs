// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface INonNullSlotRecorder
{
    // Records that the block dereferenced the slot's address or stored a non-null one to it.
    void Record((bool IsArgument, int Index) slot, int block, ByRefEvidence evidence);
}
