// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal sealed class CallReplacementMethodFinder(IReadOnlyDictionary<string, ManagedAssembly> assemblies) :
    ICallReplacementMethodFinder
{
    private readonly IReadOnlyDictionary<string, ManagedAssembly> _assemblies = assemblies ??
        throw new ArgumentNullException(nameof(assemblies));

    public CallReplacementMethodDefinition Find(CallReplacementMethod method)
    {
        if (!_assemblies.TryGetValue(method.Assembly, out var assembly))
            throw InvalidCallReplacementException.Create(method, "its assembly is not in the compilation");
        var version = assembly.Reader.GetGuid(assembly.Reader.GetModuleDefinition().Mvid);
        if (version != method.ModuleVersion)
        {
            throw InvalidCallReplacementException.Create(method,
                $"the list was made for another build, for '{assembly.Path}' is module version {version}");
        }
        // The definition's own row, not a member the compiler adds under a token of its own.
        var handle = MetadataTokens.EntityHandle(method.MetadataToken);
        if (handle.Kind != HandleKind.MethodDefinition || handle.IsNil ||
            MetadataTokens.GetRowNumber(handle) > assembly.Reader.MethodDefinitions.Count)
        {
            throw InvalidCallReplacementException.Create(method, "the token names no method definition");
        }
        var definition = (MethodDefinitionHandle)handle;
        return assembly.Reader.GetMethodDefinition(definition).RelativeVirtualAddress != 0
            ? new(assembly, definition)
            : throw InvalidCallReplacementException.Create(method, "the method has no body");
    }
}
