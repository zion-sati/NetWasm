// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Fields;

internal sealed class LiteralValueReader : ILiteralValueReader
{
    public ulong? Read(MetadataReader reader, Constant constant, EntityKey field)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var value = reader.GetBlobReader(constant.Value);
        ulong? raw;
        try
        {
            raw = constant.TypeCode switch
            {
                ConstantTypeCode.Boolean or ConstantTypeCode.Byte or ConstantTypeCode.SByte => value.ReadByte(),
                ConstantTypeCode.Char or ConstantTypeCode.UInt16 or ConstantTypeCode.Int16 => value.ReadUInt16(),
                ConstantTypeCode.Int32 or ConstantTypeCode.UInt32 => value.ReadUInt32(),
                ConstantTypeCode.Int64 or ConstantTypeCode.UInt64 => value.ReadUInt64(),
                _ => null,
            };
        }
        catch (BadImageFormatException exception)
        {
            throw new BadImageFormatException($"field '{field}' has a truncated metadata constant", exception);
        }
        if (raw is not null && value.RemainingBytes != 0)
            throw new BadImageFormatException($"field '{field}' has trailing literal bytes");
        return raw;
    }
}
