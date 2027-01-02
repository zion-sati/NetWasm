// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// An interface a call returns hides the class of its object, as GetEnumerator does: where the value the call takes is
// known, the method called is, and so is that class.
internal sealed class ValueCarrierClassifier(ICalledMethodResolver calledMethods, ITypeDefinitionResolver typeDefinitions) : IValueCarrierClassifier
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public bool Carries(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation switch
        {
            CilOperation.Duplicate or CilOperation.CastClass or CilOperation.IsInstance => true,
            CilOperation.Call or CilOperation.CallVirtual =>
                _calledMethods.Resolve(instruction) is { Signature: { ReturnType: CliValueKind.ManagedReference, ReturnSignatureType: var type } } &&
                type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation && _typeDefinitions.ResolveTypeIdentity(type) is { IsInterface: true } or { IsAbstract: true },
            _ => false,
        };
    }
}
