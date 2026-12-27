// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// A place in code being written.
internal abstract record CodeLabel
{
    private CodeLabel()
    {
    }

    // A block of the method: its own code, or its copy in the handler written for a part.
    internal sealed record Block(int Index, int? HandlerOf = null) : CodeLabel;

    // The instruction a protected part is entered from.
    internal sealed record Landing(int Part) : CodeLabel;

    // Where a block of a protected part goes to leave it.
    internal sealed record Exit(int Of) : CodeLabel;
}
