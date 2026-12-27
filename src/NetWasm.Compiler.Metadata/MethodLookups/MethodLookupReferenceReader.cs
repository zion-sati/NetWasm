// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.MethodLookups;

internal sealed class MethodLookupReferenceReader : IMethodLookupReferenceReader
{
    public ImmutableHashSet<int> Read(MetadataReader assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return [.. assembly.MemberReferences.Where(handle => IsLookup(assembly, assembly.GetMemberReference(handle)))
            .Select(static handle => MetadataTokens.GetToken(handle))];
    }

    private static bool IsLookup(MetadataReader assembly, MemberReference member) =>
        assembly.StringComparer.Equals(member.Name, "GetMethod") && member.Parent.Kind == HandleKind.TypeReference &&
        assembly.GetTypeReference((TypeReferenceHandle)member.Parent) is var type &&
        assembly.StringComparer.Equals(type.Namespace, "System") && assembly.StringComparer.Equals(type.Name, "Type");
}
