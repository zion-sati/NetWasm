// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace NetWasm.FastEdits.Outlines;

internal sealed class AssemblyOutliner : IAssemblyOutliner
{
    public AssemblyOutline Outline(ImmutableArray<byte> assembly, ImmutableArray<byte> symbols)
    {
        using var file = new PEReader(assembly);
        using var symbolFile = MetadataReaderProvider.FromPortablePdbImage(symbols);
        var reader = file.GetMetadataReader();
        var names = new MetadataNames(reader);
        var bodies = new MethodBodyWriter(reader, names);
        var lines = new MethodLineWriter(symbolFile.GetMetadataReader());
        var methods = new Dictionary<string, MethodOutline>();
        var tokens = new Dictionary<string, int>();
        foreach (var handle in reader.TypeDefinitions) AddToken(handle);
        foreach (var handle in reader.FieldDefinitions) AddToken(handle);
        foreach (var handle in reader.MethodDefinitions)
        {
            var address = reader.GetMethodDefinition(handle).RelativeVirtualAddress;
            methods[AddToken(handle)] = new(address == 0 ? "" : bodies.Write(file.GetMethodBody(address)), lines.Write(handle));
        }
        return new(new DefinitionWriter(reader, names).Write(), methods.ToFrozenDictionary(), tokens.ToFrozenDictionary());

        string AddToken(EntityHandle handle)
        {
            var name = names.Name(handle);
            return tokens.TryAdd(name, MetadataTokens.GetToken(handle)) ? name : throw new BuildNeededException($"The assembly defines {name} twice.");
        }
    }
}
