// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes the types and fields the program has, and what it asks of them as it runs.</summary>
internal sealed class KeptTypesWriter : IKeptProgramPartWriter
{
    public void Write(ReachableProgram program, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Many(program.Types, writer.Entity);
        writer.Many(program.Fields, writer.Entity);
        writer.Many(program.ConstructedTypes, writer.Type);
        writer.Values(program.ConstructedFields, writer.Field);
        writer.Many(program.RuntimeTypes, writer.Type);
        writer.Many(program.TypeObjects, writer.Type);
        writer.Many(program.RuntimeTypeDefinitions, writer.Entity);
        writer.Many(program.AllocatedTypes, writer.Type);
        writer.Many(program.DelegateTypes, writer.Type);
        writer.Many(program.RemovedObjectTypes, writer.Type);
        writer.Many(program.UninitializedObjectTypes, writer.Type);
        writer.Many(program.EnumMetadataRequirements, requirement =>
        {
            writer.Bool(requirement.Type is not null);
            if (requirement.Type is { } type) writer.Entity(type);
            writer.Int((int)requirement.Payload);
        });
        writer.Many(program.StructMarshallingTypes, writer.Type);
        writer.Bool(program.StructMarshallingFieldNames);
        writer.Pairs(program.StructMarshallingConstructors, writer.Type, writer.Method);
        writer.Pairs(program.Finalizers, writer.Type, writer.Method);
        writer.Optional(program.SharedArrays, arrays =>
        {
            writer.Many(arrays.Types, writer.Type);
            writer.Method(arrays.TypeOf);
        });
        writer.Many(program.ArrayStoreTests, test =>
        {
            writer.Type(test.ElementType);
            writer.Many(test.StoredTypes, writer.Type);
        });
    }
}
