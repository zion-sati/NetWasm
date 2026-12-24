// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

// What hoisting calls out of a body's loops builds up as it goes: the replacements of its instructions, the instructions
// an enclosing loop already moved, and the locals that hold the moved values.
internal sealed class CallHoistingState(CilMethodBody body, int[] landed, HashSet<(bool Argument, int Index)> exposed)
{
    private List<CilInstruction>[]? _replacements;

    public CilMethodBody Body { get; } = body ?? throw new ArgumentNullException(nameof(body));

    public ImmutableArray<CilInstruction> Instructions => Body.Instructions;

    // How many instructions before each index a branch lands on, so a window's landings are counted at once.
    public int[] Landed { get; } = landed ?? throw new ArgumentNullException(nameof(landed));

    public CliValueKind?[] Kinds { get; } = new CliValueKind?[body.Instructions.Length];

    public HashSet<(bool Argument, int Index)> Exposed { get; } = exposed ?? throw new ArgumentNullException(nameof(exposed));

    public ImmutableArray<CliValueKind>.Builder Locals { get; } = body.Locals.ToBuilder();

    public ImmutableArray<CliTypeIdentity>.Builder LocalTypes { get; } = body.LocalSignatureTypes.ToBuilder();

    // What replaces each instruction, as the instruction alone until a move changes it; made on first use, so a body
    // nothing moves out of never has one.
    public List<CilInstruction>[] Replacements =>
        _replacements ??= [.. Instructions.Select(static instruction => new List<CilInstruction> { instruction })];

    public bool HasReplacements => _replacements is not null;

    public HashSet<int> Claimed { get; } = [];

    // Each call an enclosing loop moved, by its index, with its window's first instruction. Loops come outermost first,
    // so a nested loop sees what its enclosing loops moved.
    public Dictionary<int, int> Hoisted { get; } = [];
}
