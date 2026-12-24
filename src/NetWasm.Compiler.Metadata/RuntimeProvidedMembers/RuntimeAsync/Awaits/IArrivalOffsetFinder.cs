// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// Finds the offsets control can arrive at other than by falling through.
internal interface IArrivalOffsetFinder
{
    HashSet<int> Find(CilMethodBody body);
}
