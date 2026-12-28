// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IDataDifferenceFinder
{
    // The parts of a segment that differ from a program's memory.
    IEnumerable<DataSegment> Find(DataSegment segment, byte[] image);
}
