// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IHostObjectReader
{
    // Adds what a boundary needs to wrap a JavaScript object; nothing for any other type.
    void Read(CliTypeIdentity type, ReachabilityRequirements into);
}
