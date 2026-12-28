// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeObjectProducibilityAnalyzer
{
    // The types whose Type object the program can make, or null when it can make any registered type's (a scan of the type
    // table is reachable that can find every type).
    ProducibleTypeObjects? Producible(ReachableProgram program);
}
