// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis;

internal interface ITypeFieldInitializerReader
{
    // For a constructor, each private read-only field of type Type that its class declares, and the type the constructor starts by
    // giving it: "?" where only a running program can tell. For another method, "?" for each such field that it may write. Each names
    // the constructed class whose method it is, as a generic class may give the field another type in each.
    IEnumerable<string> Read(ReachableMethodAnalysis analysis);
}
