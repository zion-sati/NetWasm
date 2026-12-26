// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.IO.Hashing;
using System.Linq;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>
/// Reads the fields by the tokens the running program gave them, in the order its objects have them: the source may list
/// them in another, and a field that lives beside the objects is not in them.
/// </summary>
internal sealed class ObjectFieldFingerprinter : IObjectFieldFingerprinter
{
    public InputFingerprint Fingerprint(ManagedAssembly assembly, EntityHandle definition, InputFingerprint shape)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        if (definition.Kind != HandleKind.TypeDefinition) return shape;
        var fields = assembly.Types[assembly.Tokens.Of(definition)].Fields.Select(field => assembly.Fields[field.MetadataToken])
            .Where(static field => !field.IsStatic && !field.IsBesideObject).Select(static field => field.Key.MetadataToken).Order().ToArray();
        Span<byte> content = stackalloc byte[16];
        var hash = new XxHash128();
        BinaryPrimitives.WriteUInt64LittleEndian(content, shape.First);
        BinaryPrimitives.WriteUInt64LittleEndian(content[8..], shape.Second);
        hash.Append(content);
        foreach (var field in fields)
        {
            BinaryPrimitives.WriteInt32LittleEndian(content, field);
            hash.Append(content[..4]);
        }
        var digest = hash.GetCurrentHashAsUInt128();
        return new((ulong)(digest >> 64), (ulong)digest);
    }
}
