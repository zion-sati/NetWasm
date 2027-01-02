// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The methods an edit writes, analyzed in rounds: each round's bring those the next one needs. Added are the ones the program
/// had no function for, and Declarations the virtual methods whose shared dispatch functions get a case for a new type.
/// </summary>
internal sealed record EditRounds(ImmutableArray<EditedMethods> Rounds, ImmutableArray<WrittenMethod> Added)
{
    public ImmutableArray<AnsweredDeclaration> Declarations { get; init; } = [];
}
