// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs;

// The attribute is of the library that System.Object is of. Another type of that name, of the assembly itself or of a library, is an
// attribute like any other.
internal sealed class ExtensionMarkFinder : IExtensionMarkFinder
{
    public CustomAttributeHandle Find(MetadataReader reader, CustomAttributeHandleCollection attributes)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return attributes.FirstOrDefault(handle =>
            reader.GetCustomAttribute(handle).Constructor is { Kind: HandleKind.MemberReference } constructor &&
            reader.GetMemberReference((MemberReferenceHandle)constructor).Parent is { Kind: HandleKind.TypeReference } parent &&
            Is(reader, (TypeReferenceHandle)parent, "System.Runtime.CompilerServices", "ExtensionAttribute") &&
            reader.TypeReferences.FirstOrDefault(type => Is(reader, type, "System", "Object")) is { IsNil: false } root &&
            reader.GetTypeReference(root).ResolutionScope == reader.GetTypeReference((TypeReferenceHandle)parent).ResolutionScope);
    }

    private static bool Is(MetadataReader reader, TypeReferenceHandle handle, string space, string name)
    {
        var type = reader.GetTypeReference(handle);
        return reader.StringComparer.Equals(type.Name, name) && reader.StringComparer.Equals(type.Namespace, space);
    }
}
