// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal interface ITypeTestDecider
{
    // Whether isinst of the closed target passes every object the fact describes, or none.
    TypeTestAnswer Decide(TypeFact fact, CliTypeIdentity target);
}
