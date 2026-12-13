// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Whether an else-if chain of so many conditions, whose arms rejoin at one block, is emitted flat (a labeled block
// each taken arm branches out of, the false path continuing in the same sequence) rather than nested, each later
// condition in the else of the one before. Nesting costs a level of output per arm, which Binaryen and engines walk
// recursively.
internal interface IElseIfChainPolicy
{
    bool Flattens(int conditions);
}

// Flat from a chain of the given number of conditions on.
internal sealed class ElseIfChainPolicy(int minimumConditions) : IElseIfChainPolicy
{
    // A preset's chains (counted in links, each condition but the last), by its structuring size stance: the size-aware
    // presets (Os, Oz) keep chains of up to three links nested, which wasm-opt shrinks further (flat, they grew Oz modules
    // by 0.3 to 1.1%); the speed presets (O1-O3) keep two links nested, whose arms Binaryen turns into selects and
    // fall-throughs (flat, Regula and Memory.Slice ran 5 to 8% more instructions and the O3 micro runner was 1.2 KB
    // larger) and flatten from three, which is both smaller and faster; None and O0 flatten from two. Long chains flatten
    // at every preset.
    public static ElseIfChainPolicy For(BranchPrefixDuplicationPolicy duplication) => new(duplication switch
    {
        BranchPrefixDuplicationPolicy.SizeAware => 4,
        BranchPrefixDuplicationPolicy.Speed => 3,
        _ => 2,
    });

    public bool Flattens(int conditions) => conditions >= minimumConditions;
}
