// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.TryReentries;

// Where the lowered body has each original offset's instruction (and the body's end) and each try's entry point, and the
// lowered body's length.
internal sealed record TryEntryPlacement(
    IReadOnlyDictionary<int, int> Starts,
    IReadOnlyDictionary<ExceptionZone, int> Entries,
    int Length);
