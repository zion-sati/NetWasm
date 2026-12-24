// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal sealed class NonNullSlotRecorder : INonNullSlotRecorder
{
    public void Record((bool IsArgument, int Index) slot, int block, ByRefEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        (CollectionsMarshal.GetValueRefOrAddDefault(evidence.ShownNonNull, slot, out _) ??= []).Add(block);
    }
}
