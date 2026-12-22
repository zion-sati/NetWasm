// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

internal interface IConstructionDestinationFinder
{
    // The store that receives the value type constructed at `construction`, when the value can be built in its local
    // instead.
    int? Find(StackSlotProducers producers, int construction, CliTypeIdentity type);
}
