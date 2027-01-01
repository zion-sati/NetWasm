// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal interface ITypeTestRunPlanner
{
    // The type ids that a test for a type compares with, given the types of the program's objects that pass it.
    TypeTestRuns Plan(CliTypeIdentity tested, ImmutableArray<CliTypeIdentity> matching);
}
