// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// The reference stores of the emitted body that need no covariant check: the ones the exact array store analysis
// proves on the final, structured body, which exception discovery asked the same analysis about before.
internal sealed class ArrayStoreCheckPlanner(
    IArgumentSignatureTypeResolver arguments,
    IExactArrayStoreAnalysis stores) : IArrayStoreCheckPlanner
{
    private readonly IArgumentSignatureTypeResolver _arguments = arguments ??
        throw new ArgumentNullException(nameof(arguments));
    private readonly IExactArrayStoreAnalysis _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public ImmutableHashSet<int> Plan(StructuredMethod method, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(method);
        return enabled
            ? _stores.ExactStores(method.Header.Instructions, method.InstructionEntryStacks, method.Header.LocalSignatureTypes,
                index => _arguments.Resolve(method.Header, index))
            : [];
    }
}
