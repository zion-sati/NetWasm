// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IMadeTypeJoiner
{
    // The plans of a program that makes objects of the types too, which it has.
    UnitPlans Join(UnitPlans plans, ImmutableArray<CliTypeIdentity> types);
}
