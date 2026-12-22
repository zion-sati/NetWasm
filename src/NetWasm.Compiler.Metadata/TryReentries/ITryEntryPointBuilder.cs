// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface ITryEntryPointBuilder
{
    // The try's entry point: a nop that falls into the try, whose first instructions, when a catch re-enters it, are a
    // dispatch that reads the entry local, resets it and branches to the target it numbers, or goes on at the try's own
    // first instruction when it is 0.
    ImmutableArray<LoweredInstruction> Build(ExceptionZone zone, TryEntryPlan plan, TryEntryPlacement placement);
}
