// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IRootSourceRemover
{
    // The root map without the sources that need no publication at a safepoint (its offset), its slots allocated again
    // for what remains.
    MethodRootMap Remove(MethodRootMap roots, Func<int, RootSource, bool> unrooted);
}
