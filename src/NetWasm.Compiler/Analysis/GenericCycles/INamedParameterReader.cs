// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal interface INamedParameterReader
{
    // Which of a method's type parameters its own code names; null where every one counts.
    ImmutableArray<bool>? Read(MethodInstanceModel method);
}
