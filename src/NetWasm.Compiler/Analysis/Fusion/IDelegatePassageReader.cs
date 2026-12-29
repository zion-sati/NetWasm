// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IDelegatePassageReader
{
    // The delegate made over the object the instruction at `load` pushed, when the method and every callee only invoke it,
    // test it, drop it or pass it on; null otherwise, and where the object is in no new delegate.
    DelegatePassage? Read(ObjectReplacementMethod method, int load);
}

// The index of the newobj that makes a delegate, and the calls that take it.
internal readonly record struct DelegatePassage(int Creation, ImmutableArray<ObjectCall> Calls);
