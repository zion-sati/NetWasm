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
internal static class FoldedFieldReads
{
    internal static FieldDefinitionModel? First(
        ImmutableArray<CilInstruction> instructions,
        ImmutableHashSet<EntityKey> writtenFields,
        InstantiationFieldWrites instanceWrites,
        IFieldRepository fields,
        ITypeRepository types,
        ITypeDefinitionResolver typeDefinitions)
    {
        ArgumentNullException.ThrowIfNull(writtenFields);
        ArgumentNullException.ThrowIfNull(instanceWrites);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(typeDefinitions);
        for (var index = 0; index < instructions.Length; index++)
        {
            var load = instructions[index];
            if (load.Operation == CilOperation.LoadStaticField)
            {
                if (index > 0 && instructions[index - 1].Operation == CilOperation.Volatile) continue;
                var field = fields.GetField(CilOperands.FieldKey(load.Operand));
                if (!writtenFields.Contains(field.Key) && StaticFieldConstantLoads.HoldsFoldableDefault(field, typeDefinitions))
                    return field;
            }
            else if (load.Operation == CilOperation.LoadField &&
                !(index + 1 < instructions.Length && instructions[index + 1].Operation == CilOperation.Pop))
            {
                // A load whose value is dropped has nothing to fold; a struct's fields are written whole, so never folded.
                var field = fields.GetField(CilOperands.FieldKey(load.Operand));
                if (!field.IsStatic && !instanceWrites.Writes(field.Key, load.Operand) &&
                    !types.GetTypeDefinition(field.DeclaringType).IsValueType &&
                    StaticFieldConstantLoads.Storage(field.SignatureType, typeDefinitions) is not null)
                {
                    return field;
                }
            }
        }
        return null;
    }
}
