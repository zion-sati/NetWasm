// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.TryReentries;

// A body's zones by range: the zones that share each range, each range's parent (the innermost other range around it, or
// -1), and the innermost range around each instruction's offset (or -1).
internal sealed record ExceptionZoneNesting(
    ExceptionZone[][] Zones,
    int[] Parents,
    IReadOnlyDictionary<int, int> InnermostAt);
