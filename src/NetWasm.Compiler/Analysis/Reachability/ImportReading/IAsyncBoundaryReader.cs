// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IAsyncBoundaryReader
{
    // Adds what an asynchronous import or export boundary needs; the method's binding, or null where it has none.
    JavaScriptAsyncMethodBinding? Read(ReachabilityImportRequest request, ReachabilityRequirements into);
}
