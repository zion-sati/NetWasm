// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

// Whether a call runs the called method's own function, which takes a struct argument by its fields and returns a
// struct in results, so its arguments and result may stay in lanes or in the caller's parameters. A call to an abstract
// method, as an interface's, runs the function of one that implements it, by the same convention. A method the
// compiler expands in place (one the runtime intrinsic registry names, such as the tuple Math.DivRem) and a method with
// no managed body (an import) move their values their own way. [Intrinsic] on a method the registry doesn't name, as on
// MemoryExtensions.SequenceEqual, only tells the inliner to take it where it is small.
internal interface IStructConventionCallClassifier
{
    bool CallsBody(MethodInstanceModel called);
}

internal sealed class StructConventionCallClassifier(IRuntimeIntrinsicRegistry intrinsics) : IStructConventionCallClassifier
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool CallsBody(MethodInstanceModel called)
    {
        ArgumentNullException.ThrowIfNull(called);
        var definition = called.Definition;
        return (definition.HasManagedBody || definition.IsAbstract || definition.RuntimeAsyncBodyOf is not null) &&
            !_intrinsics.TryGetIntrinsic(definition.Key, out _);
    }
}
