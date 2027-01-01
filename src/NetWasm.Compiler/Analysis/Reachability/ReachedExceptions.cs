// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability;

internal sealed class ReachedExceptions
{
    public bool Throws { get; set; }

    public bool CleansUp { get; set; }

    public bool CanReplace => Throws && CleansUp;
}
