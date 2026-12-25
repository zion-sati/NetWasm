// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata;

internal sealed class MethodLookupReferenceFinder : IMethodLookupReferenceFinder
{
    public bool Finds(MetadataReader assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return assembly.MemberReferences.Select(assembly.GetMemberReference).Any(member =>
            assembly.StringComparer.Equals(member.Name, "GetMethod") && member.Parent.Kind == HandleKind.TypeReference &&
            assembly.GetTypeReference((TypeReferenceHandle)member.Parent) is var type &&
            assembly.StringComparer.Equals(type.Namespace, "System") && assembly.StringComparer.Equals(type.Name, "Type"));
    }
}
