// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal sealed class HeldObjectTakerReader(IAccessedFieldReader fields, ICalledMethodResolver calledMethods) : IHeldObjectTakerReader
{
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public ImmutableArray<CliTypeIdentity>? Read(ImmutableArray<CilInstruction> instructions, int taker, ImmutableArray<int> producers, int load)
    {
        // Nothing comes between a prefix and its instruction.
        if (CilPrefixes.FirstOf(instructions, taker) != taker) return null;
        var above = producers.Length - 1 - producers.LastIndexOf(load);
        return instructions[taker].Operation switch
        {
            CilOperation.StoreField when above == 1 => [_fields.Read(instructions[taker]).Type],
            CilOperation.Call or CilOperation.CallVirtual => Passed(instructions[taker], above),
            _ => null,
        };
    }

    private ImmutableArray<CliTypeIdentity>? Passed(CilInstruction call, int above) =>
        // The receiver is under every parameter.
        _calledMethods.Resolve(call)?.Signature.ParameterSignatureTypes is { } parameters && above <= parameters.Length
            ? [.. parameters.Skip(parameters.Length - above)]
            : null;
}
