// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

internal sealed class StateMachineBuilderReader : IStateMachineBuilderReader
{
    public CliTypeIdentity? Read(MetadataReader reader, TypeDefinitionHandle machine, SignatureTypeProvider signatures)
    {
        ArgumentNullException.ThrowIfNull(reader);
        foreach (var handle in reader.GetTypeDefinition(machine).GetFields())
        {
            var field = reader.GetFieldDefinition(handle);
            if (reader.StringComparer.Equals(field.Name, "<>t__builder")) return field.DecodeSignature(signatures, genericContext: null);
        }
        return null;
    }
}
