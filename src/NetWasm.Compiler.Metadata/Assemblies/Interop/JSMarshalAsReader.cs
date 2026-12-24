// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

internal sealed class JSMarshalAsReader : IJSMarshalAsReader
{
    private const string Attribute = "System.Runtime.InteropServices.JavaScript.JSMarshalAsAttribute`1<";

    public JavaScriptMarshalAs Read(MetadataReader reader, MethodDefinition method, int count)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var markers = new string?[count + 1];
        foreach (var handle in method.GetParameters())
        {
            var parameter = reader.GetParameter(handle);
            if (parameter.SequenceNumber > count) continue;
            foreach (var attribute in parameter.GetCustomAttributes())
            {
                if (Marker(reader, reader.GetCustomAttribute(attribute).Constructor) is { } marker)
                    markers[parameter.SequenceNumber] = marker;
            }
        }
        return markers.All(marker => marker is null) ? JavaScriptMarshalAs.None : new([.. markers.Skip(1)], markers[0]);
    }

    // The T of a JSMarshalAs<T> constructor.
    private static string? Marker(MetadataReader reader, EntityHandle constructor)
    {
        if (constructor.Kind != HandleKind.MemberReference ||
            reader.GetMemberReference((MemberReferenceHandle)constructor).Parent is not { Kind: HandleKind.TypeSpecification } parent)
        {
            return null;
        }
        var type = reader.GetTypeSpecification((TypeSpecificationHandle)parent).DecodeSignature(new JSTypeMarkerProvider(reader), null);
        return type.StartsWith(Attribute, StringComparison.Ordinal) ? type[Attribute.Length..^1] : null;
    }
}
