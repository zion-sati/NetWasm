// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal interface IRootSourceLocalFinder
{
    // The local a root source is read from.
    int Find(MethodEmissionContext context, RootSource source);
}
