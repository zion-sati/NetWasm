// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeSwitchClosedGroupFinder
{
    // The groups of a method's comparisons that never opened and are to fold, and the types of those that opened.
    ClosedTypeSwitchGroups Find(string method, TypeSwitchMethod comparisons, TypeSwitchLedger switches);
}
