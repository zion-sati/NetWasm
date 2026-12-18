// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal sealed class UnsafeAccessorDeclarationReader(
    ICustomAttributeTypeProvider<string> valueTypes) : IUnsafeAccessorDeclarationReader
{
    private const string AccessorAttribute = "System.Runtime.CompilerServices.UnsafeAccessorAttribute";
    private const string TranslationAttribute = "System.Runtime.CompilerServices.UnsafeAccessorTypeAttribute";

    public UnsafeAccessorDeclaration? Read(MetadataReader metadata, MethodDefinition method)
    {
        // CLR synthesis does not replace a real IL body, even when annotated.
        if (method.RelativeVirtualAddress != 0) return null;
        UnsafeAccessorDeclaration? declaration = null;
        foreach (var handle in method.GetCustomAttributes())
        {
            var attribute = metadata.GetCustomAttribute(handle);
            if (AttributeName(metadata, attribute) != AccessorAttribute) continue;
            if (declaration is not null)
            {
                declaration = declaration with { IsMalformed = true };
                continue;
            }
            try
            {
                var value = attribute.DecodeValue(valueTypes);
                int kind = -1;
                bool malformed = value.FixedArguments.Length != 1 || value.FixedArguments[0].Value is not int;
                if (!malformed) kind = (int)value.FixedArguments[0].Value!;
                string? name = null;
                bool specified = false;
                foreach (var argument in value.NamedArguments)
                {
                    if (argument.Name != "Name" || specified ||
                        argument.Kind != CustomAttributeNamedArgumentKind.Property ||
                        argument.Type != "String" || argument.Value is not (null or string))
                    {
                        malformed = true;
                        continue;
                    }
                    name = argument.Value as string;
                    specified = true;
                }
                declaration = new(kind, name, specified, malformed);
            }
            catch (BadImageFormatException)
            {
                declaration = new(-1, null, false, true);
            }
        }
        if (declaration is null) return null;
        // Each UnsafeAccessorTypeAttribute names the type its position stands for; sequence number 0 is
        // the return value.
        var names = ImmutableArray.CreateBuilder<string?>();
        var unreadable = ImmutableArray.CreateBuilder<UnsafeAccessorUnreadableTypeName>();
        var inParameters = ImmutableArray.CreateBuilder<int>();
        foreach (var parameterHandle in method.GetParameters())
        {
            var parameter = metadata.GetParameter(parameterHandle);
            foreach (var handle in parameter.GetCustomAttributes())
            {
                var attribute = metadata.GetCustomAttribute(handle);
                if (AttributeName(metadata, attribute) != TranslationAttribute) continue;
                var (typeName, error) = TypeName(metadata.GetBlobReader(attribute.Value));
                if (error is { } unreadableName)
                {
                    unreadable.Add(new(parameter.SequenceNumber, unreadableName));
                    continue;
                }
                while (names.Count <= parameter.SequenceNumber) names.Add(null);
                names[parameter.SequenceNumber] = typeName;
                if (parameter.SequenceNumber > 0 && (parameter.Attributes & ParameterAttributes.In) != 0)
                    inParameters.Add(parameter.SequenceNumber - 1);
            }
        }
        inParameters.Sort();
        unreadable.Sort((left, right) => left.Position.CompareTo(right.Position));
        return names.Count == 0 && unreadable.Count == 0
            ? declaration
            : declaration with
            {
                TypeTranslations = new(names.ToImmutable())
                {
                    InParameters = inParameters.ToImmutable(),
                    UnreadableNames = unreadable.ToImmutable(),
                },
            };
    }

    // The attribute's name as the CLR reads it, whatever constructor the attribute names (caparser.h,
    // CustomAttributeParser: ValidateProlog, then GetNonNullString): the prolog, then a packed length and that many
    // UTF-8 bytes.
    private static (string? Name, UnsafeAccessorTypeNameError? Error) TypeName(BlobReader blob)
    {
        if (blob.RemainingBytes < 2 || blob.ReadUInt16() != 1 || blob.RemainingBytes == 0)
            return (null, UnsafeAccessorTypeNameError.InvalidBlob);
        var first = blob.ReadByte();
        if (first == 0xFF) return (null, UnsafeAccessorTypeNameError.InvalidBlob);
        int length;
        if ((first & 0x80) == 0)
        {
            length = first;
        }
        else if ((first & 0xC0) == 0x80 && blob.RemainingBytes >= 1)
        {
            length = (first & 0x3F) << 8 | blob.ReadByte();
        }
        else if ((first & 0xE0) == 0xC0 && blob.RemainingBytes >= 3)
        {
            length = (first & 0x1F) << 24 | blob.ReadByte() << 16 | blob.ReadByte() << 8 | blob.ReadByte();
        }
        else
        {
            return (null, UnsafeAccessorTypeNameError.Overflow);
        }
        return length > blob.RemainingBytes
            ? (null, UnsafeAccessorTypeNameError.Overflow)
            : (blob.ReadUTF8(length), null);
    }

    private string AttributeName(MetadataReader metadata, CustomAttribute attribute)
    {
        var owner = attribute.Constructor.Kind == HandleKind.MethodDefinition
            ? metadata.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType()
            : metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
        return owner.Kind switch
        {
            HandleKind.TypeDefinition => valueTypes.GetTypeFromDefinition(metadata, (TypeDefinitionHandle)owner, 0),
            HandleKind.TypeReference => valueTypes.GetTypeFromReference(metadata, (TypeReferenceHandle)owner, 0),
            _ => string.Empty,
        };
    }
}
