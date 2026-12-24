// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class GeneratedRegexMethodReader : IGeneratedRegexMethodReader
{
    public IReadOnlyDictionary<string, CallReplacementMethod> Read(string assemblyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyPath);
        using var image = new PEReader(File.OpenRead(assemblyPath));
        var metadata = image.GetMetadataReader();
        var assembly = metadata.GetString(metadata.GetAssemblyDefinition().Name);
        var version = metadata.GetGuid(metadata.GetModuleDefinition().Mvid);
        var calls = metadata.GetTypeDefinition(metadata.TypeDefinitions.Single(handle =>
            metadata.GetTypeDefinition(handle) is var type &&
            metadata.StringComparer.Equals(type.Name, GeneratedRegexSourceWriter.CallsType) &&
            metadata.StringComparer.Equals(type.Namespace, GeneratedRegexSourceWriter.Namespace)));
        return calls.GetMethods().ToDictionary(handle => metadata.GetString(metadata.GetMethodDefinition(handle).Name),
            handle => new CallReplacementMethod(assembly, version, MetadataTokens.GetToken(handle)), StringComparer.Ordinal);
    }
}
