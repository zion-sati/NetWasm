// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

internal interface IKnownTypeBodyAnalyzer
{
    // Null where no instruction of the method makes the Type of a known type, which is told without an analysis.
    KnownTypeBody? Analyze(CilMethodBody body);
}
