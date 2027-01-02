// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ArrayStores;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads the types and fields the program has, and what it asks of them as it runs.</summary>
internal sealed class KeptTypesReader : IKeptProgramPartReader
{
    public ReachableProgram Read(ReachableProgram program, KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(reader);
        return program with
        {
            Types = reader.Many(reader.Entity).ToProgramSet(),
            Fields = reader.Many(reader.Entity).ToProgramSet(),
            ConstructedTypes = reader.Many(reader.Type).ToProgramSet(),
            ConstructedFields = reader.Entries(reader.Field, static field => field.CanonicalName),
            RuntimeTypes = [.. reader.Many(reader.Type)],
            TypeObjects = [.. reader.Many(reader.Type)],
            RuntimeTypeDefinitions = [.. reader.Many(reader.Entity)],
            AllocatedTypes = reader.Many(reader.Type),
            DelegateTypes = reader.Many(reader.Type),
            RemovedObjectTypes = [.. reader.Many(reader.Type)],
            UninitializedObjectTypes = reader.Many(reader.Type),
            EnumMetadataRequirements = [.. reader.Many(() => new EnumMetadataRequirement(
                reader.Bool() ? reader.Entity() : null, (EnumMetadataPayload)reader.Int()))],
            StructMarshallingTypes = reader.Many(reader.Type),
            StructMarshallingFieldNames = reader.Bool(),
            StructMarshallingConstructors = reader.Pairs(reader.Type, reader.Method),
            Finalizers = reader.Pairs(reader.Type, reader.Method),
            SharedArrays = reader.Optional(() => new SharedArrayPlan(reader.Many(reader.Type), reader.Method())),
            ArrayStoreTests = reader.Many(() => new ArrayStoreTest(reader.Type(), reader.Many(reader.Type))),
        };
    }
}
