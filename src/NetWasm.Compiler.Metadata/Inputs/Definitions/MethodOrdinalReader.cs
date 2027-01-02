// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class MethodOrdinalReader : IMethodOrdinalReader
{
    private readonly IRawCilInstructionReader _instructions;
    private readonly IGeneratedNameOrdinalRewriter _names;
    private readonly IGenericDefinitionReader _generics;

    public MethodOrdinalReader(IRawCilInstructionReader instructions, IGeneratedNameOrdinalRewriter names,
        IGenericDefinitionReader generics)
    {
        _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _generics = generics ?? throw new ArgumentNullException(nameof(generics));
    }

    public IReadOnlyDictionary<int, MethodDefinitionHandle> Read(PEReader image, MetadataReader reader, TypeDefinitionHandle type)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(reader);
        var methods = new Dictionary<int, MethodDefinitionHandle>();
        var definition = reader.GetTypeDefinition(type);
        foreach (var method in definition.GetMethods())
        {
            var address = reader.GetMethodDefinition(method).RelativeVirtualAddress;
            // A lambda or a local function of a method uses what the method itself is numbered by.
            if (address == 0 || Ordinals(Name(reader, method)).Count != 0) continue;
            foreach (var instruction in _instructions.Read(image.GetMethodBody(address).GetILBytes()!))
            {
                if (instruction.Token is not { } token) continue;
                foreach (var ordinal in Names(reader, MetadataTokens.EntityHandle(token), type).SelectMany(Ordinals))
                    methods.TryAdd(ordinal, method);
            }
        }
        return methods;
    }

    private List<int> Ordinals(string name)
    {
        var ordinals = new List<int>();
        _names.Rewrite(name, ordinal =>
        {
            ordinals.Add(ordinal);
            return string.Empty;
        });
        return ordinals;
    }

    // The names of a member and of the types it is nested in up to the type; none for a member of another type.
    private List<string> Names(MetadataReader reader, EntityHandle handle, TypeDefinitionHandle type)
    {
        var names = new List<string>();
        var owner = handle;
        switch (handle.Kind)
        {
            case HandleKind.MethodSpecification:
                return Names(reader, reader.GetMethodSpecification((MethodSpecificationHandle)handle).Method, type);
            case HandleKind.MethodDefinition:
                names.Add(Name(reader, (MethodDefinitionHandle)handle));
                owner = reader.GetMethodDefinition((MethodDefinitionHandle)handle).GetDeclaringType();
                break;
            case HandleKind.FieldDefinition:
                var field = reader.GetFieldDefinition((FieldDefinitionHandle)handle);
                names.Add(reader.GetString(field.Name));
                owner = field.GetDeclaringType();
                break;
            case HandleKind.MemberReference:
                var member = reader.GetMemberReference((MemberReferenceHandle)handle);
                names.Add(reader.GetString(member.Name));
                owner = member.Parent;
                break;
        }
        if (owner.Kind == HandleKind.TypeSpecification) owner = _generics.Read(reader, (TypeSpecificationHandle)owner);
        while (owner.Kind == HandleKind.TypeDefinition && !owner.IsNil)
        {
            if (owner == type) return names;
            var declared = reader.GetTypeDefinition((TypeDefinitionHandle)owner);
            names.Add(reader.GetString(declared.Name));
            owner = declared.GetDeclaringType();
        }
        return [];
    }

    private static string Name(MetadataReader reader, MethodDefinitionHandle method) =>
        reader.GetString(reader.GetMethodDefinition(method).Name);
}
