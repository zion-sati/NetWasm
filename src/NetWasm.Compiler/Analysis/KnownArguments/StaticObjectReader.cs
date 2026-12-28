// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A static readonly field that its type's static constructor sets first, to an object whose own constructor only initializes it,
// and sets nowhere else: C#'s `<>c.<>9`, the object its cached lambdas run on. A load starts the static constructor first, and
// no code runs between that and the store. Every instantiation of a generic type runs the same constructor, so the store must be
// in the field of the constructor's own instantiation.
internal sealed class StaticObjectReader(
    IFieldRepository fields,
    ITypeRepository types,
    IMethodRepository methods,
    ICalleeMethodBodyReader methodBodies,
    ICalledMethodResolver calledMethods,
    IPureConstructorClassifier pureConstructors,
    IOwnStaticFieldClassifier ownFields) : IStaticObjectReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ?? throw new ArgumentNullException(nameof(methodBodies));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IPureConstructorClassifier _pureConstructors = pureConstructors ?? throw new ArgumentNullException(nameof(pureConstructors));
    private readonly IOwnStaticFieldClassifier _ownFields = ownFields ?? throw new ArgumentNullException(nameof(ownFields));
    private readonly ConcurrentDictionary<EntityKey, bool> _set = new();

    public bool IsAlwaysSet(EntityKey field) => _set.GetOrAdd(field, Read);

    private bool Read(EntityKey key)
    {
        if (_fields.GetField(key) is not { IsStatic: true, IsInitOnly: true } field ||
            _types.GetTypeDefinition(field.DeclaringType).FindStaticConstructor(_methods) is not { } constructorKey)
        {
            return false;
        }
        var constructor = _methods.GetMethod(constructorKey);
        if (!_methodBodies.TryReadMethodBody(constructor, out var body))
        {
            return false;
        }
        var instructions = body.Instructions;
        var sequence = new InstructionSequence(instructions);
        var creation = sequence.Next(-1);
        var store = creation < instructions.Length ? sequence.Next(creation) : creation;
        return store < instructions.Length &&
            instructions[creation].Operation == CilOperation.NewObject &&
            instructions[store].Operation == CilOperation.StoreStaticField && IsOf(instructions[store], key) &&
            _ownFields.Classify(constructor, null, instructions[store]) &&
            _calledMethods.Resolve(instructions[creation]) is { DeclaringType.IsValueType: false } made && _pureConstructors.Classify(made) &&
            instructions.Count(instruction => instruction.Operation is CilOperation.StoreStaticField or CilOperation.LoadStaticFieldAddress &&
                IsOf(instruction, key)) == 1;
    }

    private static bool IsOf(CilInstruction instruction, EntityKey field) => CilOperands.FieldKey(instruction.Operand) == field;
}
