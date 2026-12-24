// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// Where the dispatch passes on its way to a resume point: a loop or a protected block, the offsets it covers, and where
// the dispatch enters it (Head): a loop's head, or a protected block's start. A protected block is entered only by
// falling into it, so the dispatch reaches it through an entry just before it.
internal sealed record RuntimeAsyncPoint(int Start, int End, bool IsProtected, int Head)
{
    public CilBodyLabel Body { get; } = new();

    public CilBodyLabel Entry { get; } = new();
}
