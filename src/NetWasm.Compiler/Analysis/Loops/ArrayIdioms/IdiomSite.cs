// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

// A loop whose body is one array store and the increment: where its entry jump and the store are, its counter, the type
// of the elements it stores, its test and what the method says about its arrays.
internal sealed record IdiomSite(
    ImmutableArray<CilInstruction> Instructions,
    int Jump,
    int Store,
    int Counter,
    CliTypeIdentity Element,
    LoopTest Test,
    LoopFacts Facts);
