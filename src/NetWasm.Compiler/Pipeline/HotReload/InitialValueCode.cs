// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// The code of a static constructor that gives fields their initial values, and what each instruction takes, the lowest value first.
/// </summary>
internal sealed record InitialValueCode(ImmutableArray<CilInstruction> Instructions, ImmutableArray<ImmutableArray<InitialValueInput>> Inputs)
{
    // The instructions that push an object that was there before the constructor ran, or an address in one, as far as the code tells.
    public ImmutableHashSet<int> LiveObjects { get; init; } = [];
}
