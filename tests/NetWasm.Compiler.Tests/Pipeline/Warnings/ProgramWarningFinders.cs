// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

internal static class ProgramWarningFinders
{
    // What a finder tells of a program, by the methods' own names where the test names none.
    public static ImmutableArray<ProgramWarning> Find(IProgramWarningFinder finder, ReachableProgram program, ISymbolFormatter? symbols = null) =>
        [.. finder.Find(program, symbols ?? ValidationTestData.Symbols(), EditedMethodFixtures.Preparation())];
}
