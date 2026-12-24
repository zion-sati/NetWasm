// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeSwitchGroupFactNamer
{
    // The facts the group's comparison holds back, each named with its kind.
    IEnumerable<string> Name(TypeSwitchGroup group);
}
