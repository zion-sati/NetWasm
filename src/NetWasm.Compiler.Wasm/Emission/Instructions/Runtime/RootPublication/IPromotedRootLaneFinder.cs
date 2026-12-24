// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal interface IPromotedRootLaneFinder
{
    // The local holding a reference or byref field of a promoted aggregate, which the value frame holds only around
    // materializations.
    int? Find(InstructionEmissionRequest request, RootSource source);
}
