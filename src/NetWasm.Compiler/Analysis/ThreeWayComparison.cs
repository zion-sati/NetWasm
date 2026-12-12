// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A three-way comparison of Left and Right (a load of a local or an argument each) that a body computes from Start:
// Values holds its value for each ordering of Left and Right, less, equal and greater, and Comparisons the instructions
// that compare them, which must compare two integers of one kind. A sign-only comparison holds some value of the sign
// Values gives, as a difference does, so only a test of it against zero reads an ordering from it.
internal sealed record ThreeWayComparison(
    int Start,
    CilInstruction Left,
    CilInstruction Right,
    bool Unsigned,
    ImmutableArray<int> Values,
    ImmutableArray<CilInstruction> Comparisons,
    bool SignOnly);
