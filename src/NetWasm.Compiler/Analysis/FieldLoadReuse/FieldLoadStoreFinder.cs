// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal sealed class FieldLoadStoreFinder(
    IFieldRepository fields,
    IFieldContainers containers,
    IFieldStoreOwnerFinder storeOwners) : IFieldLoadStoreFinder
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFieldContainers _containers = containers ?? throw new ArgumentNullException(nameof(containers));
    private readonly IFieldStoreOwnerFinder _storeOwners = storeOwners ?? throw new ArgumentNullException(nameof(storeOwners));

    // The stores whose value a later read can take: a slot's field store or a static field store, without a prefix,
    // of a field that holds the stored value unchanged.
    public Dictionary<int, FieldLoadKey> Find(CilMethodBody body, FieldLoadScan scan)
    {
        var instructions = body.Instructions;
        var stores = new Dictionary<int, FieldLoadKey>();
        var owners = _storeOwners.Find(instructions, scan.BlockStarts);
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (scan.FilterOffsets.Contains(instruction.Offset) ||
                instruction.Operation is not (CilOperation.StoreField or CilOperation.StoreStaticField) ||
                index > 0 && instructions[index - 1].Operation is CilOperation.Volatile or CilOperation.Unaligned ||
                FieldOperand.Describe(instruction.Operand, _fields) is not { } field ||
                scan.AddressedFields.Contains(field.Definition) || !HoldsStoredValue(field.Type))
            {
                continue;
            }
            if (instruction.Operation == CilOperation.StoreStaticField)
            {
                stores[index] = new FieldLoadKey(null, field.Field, field.Definition, field.DeclaringType, FieldContainer.Object);
            }
            else if (owners.TryGetValue(index, out var owner) && !scan.ExposedSlots.Contains(owner))
            {
                stores[index] = new FieldLoadKey(owner, field.Field, field.Definition, field.DeclaringType,
                    _containers.Of(body, owner, instruction.Operand));
            }
        }
        return stores;
    }

    // Whether a field reads back exactly the stack value stored to it: a narrower integer, a float or an enum
    // whose size the type does not say may be converted on the way in.
    private static bool HoldsStoredValue(CliTypeIdentity type) => type.Shape != CliTypeShape.Modified && type.StackKind switch
    {
        CliValueKind.I8 or CliValueKind.NativeInt => true,
        CliValueKind.I4 => type.Shape == CliTypeShape.Primitive && type.CanonicalName is "primitive:i4" or "primitive:u4",
        // A by-reference type sits on the stack as a managed address.
        CliValueKind.ManagedReference => !type.IsValueType,
        _ => false,
    };
}
