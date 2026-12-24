// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.TryReentries;

// The tries given an entry point: by the offset they start at, outermost first (tries starting at one instruction nest);
// and for each that a catch re-enters, its entry local and the offsets its dispatch goes to, in the order of the numbers
// (from 1) the local holds.
internal sealed record TryEntryPlan(
    IReadOnlyDictionary<int, ExceptionZone[]> TriesAt,
    IReadOnlyDictionary<ExceptionZone, int> Locals,
    IReadOnlyDictionary<ExceptionZone, int[]> Targets);
