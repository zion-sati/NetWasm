// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// Where the lowered body's protected block, its catch and its exits start and end.
internal sealed record RuntimeAsyncExits
{
    public CilBodyLabel TryStart { get; } = new();

    public CilBodyLabel Handler { get; } = new();

    public CilBodyLabel HandlerEnd { get; } = new();

    public CilBodyLabel Completion { get; } = new();

    public CilBodyLabel Suspension { get; } = new();

    public CilBodyLabel Fault { get; } = new();
}
