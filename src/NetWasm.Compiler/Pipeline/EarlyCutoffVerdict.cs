// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline;

/// <summary>Whether the early cutoff applies to a compile, and why.</summary>
internal sealed record EarlyCutoffVerdict(bool Applies, string Reason)
{
    public string Report => $"early cutoff: {(Applies ? "yes" : "no")} ({Reason})\n";
}
