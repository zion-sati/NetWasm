// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

// The locals a call passes by address and the ones it writes, found so far.
internal sealed class PendingCallSynchronization
{
    public HashSet<int> Locals { get; } = [];

    public HashSet<int> Reloads { get; } = [];
}
