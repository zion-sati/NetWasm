// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// The first field load in a method body that the whole-program unwritten-field folds read as the field's default, by
// the writes a compile recorded: a static field's (UnwrittenStaticFieldProgramReducer) where nothing writes the field,
// and an instance field's of a class (UnwrittenInstanceFieldProgramReducer), through any receiver, where nothing writes
// the field in the instantiation the load names. A method analyzed alone keeps such a load, so an edited method holding
// one compiles in full. It may name a load the folds leave (an instance field's default is checked only by its type),
// never miss one they fold.
internal sealed class FoldedFieldReadFinder(
    IFieldRepository fields,
    ITypeRepository types,
    IConstantFieldStorageReader storages,
    IFoldableStaticFieldClassifier foldable) : IFoldedFieldReadFinder
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IConstantFieldStorageReader _storages = storages ?? throw new ArgumentNullException(nameof(storages));
    private readonly IFoldableStaticFieldClassifier _foldable = foldable ?? throw new ArgumentNullException(nameof(foldable));

    public FieldDefinitionModel? Find(
        ImmutableArray<CilInstruction> instructions,
        ImmutableHashSet<EntityKey> writtenFields,
        InstantiationFieldWrites instanceWrites)
    {
        ArgumentNullException.ThrowIfNull(writtenFields);
        ArgumentNullException.ThrowIfNull(instanceWrites);
        for (var index = 0; index < instructions.Length; index++)
        {
            var load = instructions[index];
            if (load.Operation == CilOperation.LoadStaticField)
            {
                if (index > 0 && instructions[index - 1].Operation == CilOperation.Volatile) continue;
                var field = _fields.GetField(CilOperands.FieldKey(load.Operand));
                if (!writtenFields.Contains(field.Key) && _foldable.Classify(field))
                    return field;
            }
            else if (load.Operation == CilOperation.LoadField &&
                !(index + 1 < instructions.Length && instructions[index + 1].Operation == CilOperation.Pop))
            {
                // A load whose value is dropped has nothing to fold; a struct's fields are written whole, so never folded.
                var field = _fields.GetField(CilOperands.FieldKey(load.Operand));
                if (!field.IsStatic && !instanceWrites.Writes(field.Key, load.Operand) &&
                    !_types.GetTypeDefinition(field.DeclaringType).IsValueType &&
                    _storages.Read(field.SignatureType) is not null)
                {
                    return field;
                }
            }
        }
        return null;
    }
}
