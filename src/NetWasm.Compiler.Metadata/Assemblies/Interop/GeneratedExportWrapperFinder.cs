// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

internal sealed class GeneratedExportWrapperFinder : IGeneratedExportWrapperFinder
{
    private readonly IAttributeFinder _attributes;

    public GeneratedExportWrapperFinder(IAttributeFinder attributes)
    {
        _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
    }

    public bool Find(MetadataReader reader, MethodDefinition method, string methodName)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(methodName);
        var prefix = $"__Wrapper_{methodName}_";
        foreach (var handle in reader.GetTypeDefinition(method.GetDeclaringType()).GetMethods())
        {
            var candidate = reader.GetMethodDefinition(handle);
            var name = reader.GetString(candidate.Name);
            if (name.Length > prefix.Length && name.StartsWith(prefix, StringComparison.Ordinal) &&
                name.AsSpan(prefix.Length).TrimStart('-').ToString() is { Length: > 0 } hash && hash.All(char.IsAsciiDigit) &&
                _attributes.Find(reader, candidate.GetCustomAttributes(), "System.Diagnostics.DebuggerNonUserCodeAttribute") is not null)
            {
                return true;
            }
        }
        return false;
    }
}
