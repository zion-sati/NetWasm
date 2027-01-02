// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.TypeReach;

// Signatures are not read: a program makes an object only with code that names the object's type.
internal sealed class TypeEntityReader(IRawCilInstructionReader instructions) : ITypeEntityReader
{
    private readonly IRawCilInstructionReader _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));

    public IReadOnlyCollection<EntityHandle> Read(ManagedAssembly assembly, TypeDefinitionHandle type)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var reader = assembly.Reader;
        var definition = reader.GetTypeDefinition(type);
        var entities = new HashSet<EntityHandle>();
        if (!definition.BaseType.IsNil) entities.Add(definition.BaseType);
        foreach (var implementation in definition.GetInterfaceImplementations())
            entities.Add(reader.GetInterfaceImplementation(implementation).Interface);
        foreach (var method in definition.GetMethods())
        {
            var address = reader.GetMethodDefinition(method).RelativeVirtualAddress;
            if (address == 0) continue;
            try
            {
                foreach (var instruction in _instructions.Read(assembly.PortableExecutableReader.GetMethodBody(address).GetILBytes()!))
                {
                    if (instruction.Token is { } token) entities.Add(MetadataTokens.EntityHandle(token));
                }
            }
            catch (Exception exception) when (exception is BadImageFormatException or ArgumentException)
            {
                // A body that is no CIL, as native code and an obfuscator's decoys are, names nothing here. It fails the
                // compile only where the program reaches it.
            }
        }

        return entities;
    }
}
