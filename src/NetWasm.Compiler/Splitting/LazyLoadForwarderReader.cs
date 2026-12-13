// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Splitting;

internal interface ILazyLoadForwarderReader
{
    // A method's [LazyLoadForwarder(pieceParameter, bodyParameter)]: how many parameters follow the body, or why the
    // attribute cannot be used; neither when the method has none.
    (int? Trailing, string? Reason) Read(MetadataReader reader, int token, int parameterCount);
}

/// <summary>
/// Reads a method's [LazyLoadForwarder] from its metadata. The attribute is found by name, as a library compiled against
/// the core library's reference assembly refers to it.
/// </summary>
internal sealed class LazyLoadForwarderReader : ILazyLoadForwarderReader
{
    private const string Namespace = CodeSplittingLibrary.Namespace;
    private const string Attribute = "LazyLoadForwarderAttribute";

    public (int? Trailing, string? Reason) Read(MetadataReader reader, int token, int parameterCount)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var handle = MetadataTokens.EntityHandle(token);
        if (handle.Kind != HandleKind.MethodDefinition ||
            MetadataTokens.GetRowNumber(handle) > reader.GetTableRowCount(TableIndex.MethodDef))
        {
            return (null, null);
        }
        var definition = reader.GetMethodDefinition((MethodDefinitionHandle)handle);
        foreach (var attributeHandle in definition.GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(attributeHandle);
            EntityHandle type = attribute.Constructor.Kind == HandleKind.MethodDefinition
                ? reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType()
                : reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
            var (space, name) = type.Kind switch
            {
                HandleKind.TypeDefinition => (reader.GetTypeDefinition((TypeDefinitionHandle)type).Namespace,
                    reader.GetTypeDefinition((TypeDefinitionHandle)type).Name),
                HandleKind.TypeReference => (reader.GetTypeReference((TypeReferenceHandle)type).Namespace,
                    reader.GetTypeReference((TypeReferenceHandle)type).Name),
                _ => (default(StringHandle), default(StringHandle)),
            };
            if (name.IsNil || reader.GetString(name) != Attribute || reader.GetString(space) != Namespace) continue;
            string? pieceName, bodyName;
            try
            {
                var value = reader.GetBlobReader(attribute.Value);
                if (value.ReadUInt16() != 1) return (null, "its attribute could not be read.");
                pieceName = value.ReadSerializedString();
                bodyName = value.ReadSerializedString();
            }
            catch (BadImageFormatException)
            {
                return (null, "its attribute could not be read.");
            }
            int? piece = null, body = null;
            foreach (var parameterHandle in definition.GetParameters())
            {
                var parameter = reader.GetParameter(parameterHandle);
                if (parameter.SequenceNumber == 0) continue;
                var parameterName = reader.GetString(parameter.Name);
                if (parameterName == pieceName) piece = parameter.SequenceNumber;
                if (parameterName == bodyName) body = parameter.SequenceNumber;
            }
            if (piece is null || body is null)
                return (null, $"it has no parameter named '{(piece is null ? pieceName : bodyName)}'.");
            if (body.Value != piece.Value + 1)
                return (null, $"its body parameter '{bodyName}' does not come right after its piece parameter '{pieceName}'.");
            return (parameterCount - body.Value, null);
        }
        return (null, null);
    }
}
