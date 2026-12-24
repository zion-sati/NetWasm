// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface INativeImportReader
{
    // What a native import asks of the program.
    ReachabilityImportAnalysis Read(ReachabilityImportRequest request);
}
