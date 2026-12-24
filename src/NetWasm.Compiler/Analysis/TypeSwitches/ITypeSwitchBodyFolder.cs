// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeSwitchBodyFolder
{
    // The body with each closed comparison answered false and the code it guarded erased, validated again.
    ManagedMethodBody Fold(ManagedMethodBody managed, IReadOnlyList<TypeSwitchGroup> closed);
}
