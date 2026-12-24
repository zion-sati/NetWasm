// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface ISoleAllocatedTypeResolver
{
    ImmutableArray<CliTypeIdentity?> Resolve(ReachableProgram program, ImmutableArray<CliTypeIdentity> types);
}
