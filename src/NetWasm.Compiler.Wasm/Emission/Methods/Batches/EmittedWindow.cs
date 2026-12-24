// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.ExceptionServices;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

/// <summary>A window of a batch's bodies: what each index gave, and the worker that emitted it.</summary>
internal sealed class EmittedWindow(int start, int count)
{
    // Bodies are emitted a window at a time and each window is consumed while the next is emitted, so what a body
    // carries only until it is consumed (with compiled units on, the queries its emission made, their keys and
    // answers) is held for two windows rather than the whole set. On the three-app repro (Debug) the whole set's
    // queries were about 4 GB of emission's 12 GB heap peak; with windows nwc peaked at 14.1 GiB, not 17.0.
    internal const int Capacity = 4096;

    public int Start { get; } = start;

    public int Count { get; } = count;

    public ManagedBodyEmission[] Results { get; } = new ManagedBodyEmission[count];

    public ManagedBodyWorker?[] Owners { get; } = new ManagedBodyWorker?[count];

    public ExceptionDispatchInfo?[] Failures { get; } = new ExceptionDispatchInfo?[count];
}
