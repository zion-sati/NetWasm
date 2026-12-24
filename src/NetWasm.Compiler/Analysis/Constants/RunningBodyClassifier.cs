// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IRunningBodyClassifier
{
    // Whether the method's IL body is what runs when it is called.
    bool Runs(MethodDefinitionModel method);
}

// A method's IL body is what runs when it is called, so what its returns hold is what its callers get and what it does is
// what a call does, when it is not an intrinsic (the JIT expands it) or a method this compiler implements, not a
// runtime-async method (its ret gives the awaited value; its caller gets the task) or the bodies the compiler makes for
// one, not a feature switch's getter (the project's setting answers it), a JSImport, an UnsafeAccessor, or a query the
// compiler answers from a fact about the whole program (IProgramFactQueries).
internal sealed class RunningBodyClassifier(IRuntimeIntrinsicRegistry intrinsics, IProgramFactQueries queries) : IRunningBodyClassifier
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IProgramFactQueries _queries = queries ?? throw new ArgumentNullException(nameof(queries));

    public bool Runs(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method is
        {
            HasBody: true, IsIntrinsic: false, IsRuntimeAsync: false, RuntimeAsyncBody: null, RuntimeAsyncBodyOf: null,
            RuntimeAsyncResumer: null, FeatureSwitch: null, JSImport: null, UnsafeAccessor: null,
        } &&
            !_intrinsics.TryGetIntrinsic(method.Key, out _) && !_queries.IsQuery(method);
    }
}
