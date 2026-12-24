// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

internal sealed class LookupReceiverReader(
    ILookupTypeChainReader chains,
    ITypeDefinitionResolver typeDefinitions) : ILookupReceiverReader
{
    private readonly ILookupTypeChainReader _chains = chains ??
        throw new ArgumentNullException(nameof(chains));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public CliTypeIdentity? Read(StackSlotProducers producers, int call, int slot)
    {
        ArgumentNullException.ThrowIfNull(producers);
        return producers.Find(call, slot) is { } receiver &&
            producers.Body.Instructions[receiver] is
            {
                Operation: CilOperation.MaterializeType, Operand: CilOperand.TypeIdentity { Value: var type },
            } &&
            !type.ContainsGenericParameters && !_chains.Read(type).Any(IsOpenDefinition)
            ? type
            : null;
    }

    // Whether the type is a generic definition no type arguments instantiate, whose members have no types to answer with.
    private bool IsOpenDefinition(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.Named && _typeDefinitions.ResolveTypeIdentity(type).GenericArity != 0;
}
