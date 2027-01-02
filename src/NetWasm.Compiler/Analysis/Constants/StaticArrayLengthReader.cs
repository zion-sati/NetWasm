// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// A static readonly field holds an array of one length, as Array.Empty<T>()'s does, where its type's static constructor
// stores `new T[n]` in it before running anything else and stores nothing in it again. No code then reads the field before
// the store: a load starts the constructor first, and until the store the constructor only loads constants and makes arrays.
// Every instantiation of a generic type runs the same constructor, so the store must be in the field of the constructor's own
// instantiation. Each type is read once.
internal sealed class StaticArrayLengthReader(
    IFieldRepository fields,
    ITypeRepository types,
    IMethodRepository methods,
    ICalleeMethodBodyReader methodBodies,
    IBranchTargetFinder branchTargets,
    IOwnStaticFieldClassifier ownFields) : IStaticArrayLengthReader
{
    private static readonly Dictionary<EntityKey, int> None = [];

    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ?? throw new ArgumentNullException(nameof(methodBodies));
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));
    private readonly IOwnStaticFieldClassifier _ownFields = ownFields ?? throw new ArgumentNullException(nameof(ownFields));
    private readonly ConcurrentDictionary<EntityKey, Dictionary<EntityKey, int>> _lengths = new();

    public int? Read(EntityKey field) =>
        _fields.GetField(field) is { IsStatic: true, IsInitOnly: true } read &&
        _lengths.GetOrAdd(read.DeclaringType, Find).TryGetValue(field, out var length) ? length : null;

    private Dictionary<EntityKey, int> Find(EntityKey type)
    {
        if (_types.GetTypeDefinition(type).FindStaticConstructor(_methods) is not { } key) return None;
        var constructor = _methods.GetMethod(key);
        if (!_methodBodies.TryReadMethodBody(constructor, out var body)) return None;

        var operations = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        var entered = _branchTargets.Find(body.Instructions);
        var lengths = new Dictionary<EntityKey, int>();
        for (var at = 0; at < operations.Length && !entered.Contains(operations[at].Offset) && RunsNothing(at); at++)
        {
            if (operations[at].Operation == CilOperation.StoreStaticField && at > 0 && operations[at - 1].Operation == CilOperation.NewArray)
            {
                lengths[CilOperands.FieldKey(operations[at].Operand)] = ((CilOperand.ConstantI4)operations[at - 2].Operand).Value;
            }
        }

        var written = operations
            .Where(static operation => operation.Operation is CilOperation.StoreStaticField or CilOperation.LoadStaticFieldAddress)
            .CountBy(static operation => CilOperands.FieldKey(operation.Operand)).ToDictionary();
        return lengths.Where(pair => written[pair.Key] == 1).ToDictionary();

        // A constant, an array of a constant length, or a store in a field of the type's own: another type's, or another
        // instantiation's, would start that one's constructor.
        bool RunsNothing(int at) => operations[at].Operation switch
        {
            CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull or
                CilOperation.LoadString or CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned => true,
            CilOperation.NewArray => at > 0 && operations[at - 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= 0 } },
            CilOperation.StoreStaticField => _ownFields.Classify(constructor, null, operations[at]),
            _ => false,
        };
    }
}
