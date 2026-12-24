// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.LeaveChains;

// A protected block or a handler: the offsets from its start up to, not including, its end.
internal readonly record struct ScopeRange(int Start, int End)
{
    public bool Contains(int offset) => offset >= Start && offset < End;

    // Whether this scope holds one that opens no earlier: callers take scopes in start order, so only the ends decide.
    public bool Holds(ScopeRange inner) => inner.End <= End;
}
