// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal interface ICallArgumentLaneFinder
{
    // The lane local holding a reference field of a struct the call takes by its fields from lanes.
    int? Find(InstructionEmissionRequest request, RootSource source);
}
