// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IArrayStoreProver
{
    // The body with the element stores that cannot throw ArrayTypeMismatchException recorded, given the entry stacks
    // its validation found.
    CilMethodBody Prove(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks);
}

// Records the element stores of the body a method emits that cannot throw ArrayTypeMismatchException, for exception
// discovery, wherever emission leaves out the checks of exact stores: a program whose every reference store is exact
// carries no ArrayTypeMismatchException. Emission asks the same analysis on the same body, so the two agree.
internal sealed class ArrayStoreProver(IExactArrayStoreAnalysis stores, bool enabled) : IArrayStoreProver
{
    // Arrays' own methods take this as System.Array, so this is never an array the analysis follows.
    private static readonly CliTypeIdentity This = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private readonly IExactArrayStoreAnalysis _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public CilMethodBody Prove(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instructionEntryStacks);
        if (!enabled)
        {
            return body;
        }
        var signature = body.MethodInstance?.Signature ?? body.Method.Signature;
        var firstParameter = body.Method.FirstParameterArgument;
        var exact = _stores.ExactStores(body.Instructions, instructionEntryStacks, body.LocalSignatureTypes,
            index => index < firstParameter ? This : signature.ParameterSignatureTypes[index - firstParameter]);
        return exact.IsEmpty ? body : body with { ArrayStoreProof = new(body.Instructions, exact) };
    }
}
