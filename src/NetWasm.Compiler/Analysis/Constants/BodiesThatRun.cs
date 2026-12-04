// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Whether a method's IL body is what runs when it is called, so what its returns hold is what its callers get: not an
// intrinsic (the JIT expands it) or a method this compiler implements, not a runtime-async method (its ret gives the
// awaited value; its caller gets the task) or the bodies the compiler makes for one, not a feature switch's getter (the
// project's setting answers it), a JSImport, an UnsafeAccessor, or a query the compiler answers from a fact about the
// whole program (IProgramFactQueries).
internal static class BodiesThatRun
{
    public static bool Runs(MethodDefinitionModel method, IRuntimeIntrinsicRegistry intrinsics, IProgramFactQueries queries) =>
        method is
        {
            HasBody: true, IsIntrinsic: false, IsRuntimeAsync: false, RuntimeAsyncBody: null, RuntimeAsyncBodyOf: null,
            RuntimeAsyncResumer: null, FeatureSwitch: null, JSImport: null, UnsafeAccessor: null,
        } &&
        !intrinsics.TryGetIntrinsic(method.Key, out _) && !queries.IsQuery(method);
}
