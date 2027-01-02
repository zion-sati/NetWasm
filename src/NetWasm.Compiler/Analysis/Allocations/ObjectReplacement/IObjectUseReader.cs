// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IObjectUseReader
{
    // How the object a load of one of the locals pushes is used, or null when it escapes.
    ObjectUse? Read(ObjectReplacementMethod method, IReadOnlySet<int> locals, int load);
}
