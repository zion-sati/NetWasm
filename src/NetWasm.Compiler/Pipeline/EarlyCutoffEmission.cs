// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

/// <summary>
/// The last compile's module with the edited methods emitted again, the compile it was kept
/// with and its facts, or why not.
/// </summary>
internal sealed record EarlyCutoffEmission(byte[]? Module, int Patched, string Account)
{
    // The account's reason is for who works on the compiler. The other one is for the build's output: a clause that names nothing of the compiler.
    public static EarlyCutoffEmission Declined(string reason, string wholeCompileReason) =>
        new(null, 0, $"early cutoff: declined ({reason})\n") { WholeCompileReason = wholeCompileReason };

    // Why the whole program is compiled where this module is not served.
    public string WholeCompileReason { get; init; } = "the last build cannot take it";

    public UnitKeptCompile? Kept { get; init; }
    public KeptCompilationFacts? Facts { get; init; }

    // Where calls of the methods it wrote can wait, by the method.
    public FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Suspensions { get; init; } = FrozenDictionary<string, ImmutableArray<SuspensionPoint>>.Empty;

    // What the edit wrote into the module, for a program that runs the last compile's.
    public PatchContent? Content { get; init; }

    // Why a program that runs the last compile's module has to start again; null where none does.
    public string? RestartReason { get; init; }
}
