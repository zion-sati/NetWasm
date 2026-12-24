// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IFrameRootExcluder
{
    // The root map without the sources the frame's map covers.
    MethodRootMap Exclude(MethodRootMap roots, ValueFrameReferenceMap frame);
}
