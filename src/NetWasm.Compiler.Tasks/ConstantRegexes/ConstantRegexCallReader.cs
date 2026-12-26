// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// An assembly that names no Regex member that takes a pattern is read no further than its references.
internal sealed class ConstantRegexCallReader(IRegexMemberReader members, IConstantCallReader calls, IRegexDeclarationReader declarations)
    : IConstantRegexCallReader
{
    private readonly IRegexMemberReader _members = members ?? throw new ArgumentNullException(nameof(members));
    private readonly IConstantCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IRegexDeclarationReader _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));

    public ImmutableArray<ConstantRegexCall> Read(string assemblyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyPath);
        using var image = new PEReader(File.OpenRead(assemblyPath));
        if (!image.HasMetadata)
            return [];
        var metadata = image.GetMetadataReader();
        var members = _members.Read(metadata);
        if (members.Count == 0 || !metadata.IsAssembly)
            return [];
        var assembly = metadata.GetString(metadata.GetAssemblyDefinition().Name);
        var version = metadata.GetGuid(metadata.GetModuleDefinition().Mvid);
        var tokens = members.Keys.ToHashSet();
        var result = ImmutableArray.CreateBuilder<ConstantRegexCall>();
        foreach (var handle in metadata.MethodDefinitions)
        {
            var address = metadata.GetMethodDefinition(handle).RelativeVirtualAddress;
            if (address == 0)
                continue;
            foreach (var call in Calls(metadata, image, address, tokens))
                if (_declarations.Read(members[call.MethodToken], call) is { } declaration)
                    result.Add(new(new(assembly, version, MetadataTokens.GetToken(handle)), call.Offset, members[call.MethodToken], declaration));
        }
        return result.ToImmutable();
    }

    private ImmutableArray<ConstantCall> Calls(MetadataReader metadata, PEReader image, int address, HashSet<int> tokens)
    {
        try
        {
            return _calls.Read(metadata, image.GetMethodBody(address), tokens);
        }
        catch (BadImageFormatException)
        {
            // An obfuscated package can carry bodies that are not CIL. The compiler reports one the program reaches.
            return [];
        }
    }
}
