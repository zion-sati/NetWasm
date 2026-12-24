// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Finds, for each variable, the instructions that read it before they write it, in order.
internal interface IExposedReadFinder
{
    IReadOnlyDictionary<int, IReadOnlyList<int>> Find(VariableTouches touches);
}
