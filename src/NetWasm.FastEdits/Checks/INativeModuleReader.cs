// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Checks;

internal interface INativeModuleReader
{
    /// <summary>What the system names of the program and each native library that this process has loaded. Nothing if the system does not tell.</summary>
    ImmutableArray<string> Read();
}
