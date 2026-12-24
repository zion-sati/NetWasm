// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface ILinearResultReader
{
    // The linear value the instruction pushes, given the kinds and origins of the stack it starts with; null where it
    // computes none that is followed.
    LinearValue? Read(CilInstruction instruction, ImmutableArray<CliValueKind> stack, IReadOnlyList<AddressOrigin> origins);
}
