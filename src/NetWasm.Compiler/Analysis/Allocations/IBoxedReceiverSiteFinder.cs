// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

internal interface IBoxedReceiverSiteFinder
{
    // Every box of a value type whose only reader is the virtual call that takes it as its receiver.
    IReadOnlyList<BoxedReceiverSite> Find(CilMethodBody body);
}
