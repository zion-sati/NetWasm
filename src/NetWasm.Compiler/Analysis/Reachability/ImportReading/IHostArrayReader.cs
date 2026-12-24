// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IHostArrayReader
{
    // Adds what a boundary needs to make an array of the host's values; nothing for a type that is no such array.
    void Read(CliTypeIdentity type, ReachabilityRequirements into);
}
