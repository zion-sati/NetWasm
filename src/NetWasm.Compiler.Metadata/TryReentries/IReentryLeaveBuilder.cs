// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface IReentryLeaveBuilder
{
    // What a catch's leave into its own try becomes: its target's number stored in the try's entry local, and a leave to
    // the try's entry point.
    ImmutableArray<LoweredInstruction> Build(TryReentry reentry, TryEntryPlan plan, TryEntryPlacement placement);
}
