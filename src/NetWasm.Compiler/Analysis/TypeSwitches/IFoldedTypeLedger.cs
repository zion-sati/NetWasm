// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

/// <summary>
/// The types, by canonical name, whose comparisons with typeof any closure build of one compile folded: the code behind such a
/// comparison may be gone from the program for good, whatever a later build can make.
/// </summary>
internal interface IFoldedTypeLedger
{
    IReadOnlyCollection<string> Types { get; }
}
