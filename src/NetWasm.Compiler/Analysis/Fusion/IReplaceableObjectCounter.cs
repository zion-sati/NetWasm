// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IReplaceableObjectCounter
{
    // How many instructions of the body make an object of each class, by the class's canonical name, of those whose
    // objects could be replaced by their fields.
    IReadOnlyDictionary<string, int> Count(CilMethodBody body);
}
