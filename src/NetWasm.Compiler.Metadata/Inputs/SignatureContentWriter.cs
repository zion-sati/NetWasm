// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>
/// Walks a signature as ECMA-335 II.23.2 lays it out, since the type tokens in it can only be told from its other numbers
/// by their place. A signature that does not follow the layout is written as its bytes, so it changes with any of them.
/// </summary>
internal sealed class SignatureContentWriter : ISignatureContentWriter
{
    private const byte Field = 0x6, Locals = 0x7, MethodInstantiation = 0xA, Generic = 0x10;

    public void Write(IBufferWriter<byte> content, SignatureForm form, BlobReader signature, IEntityFingerprinter entities)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(entities);
        var walked = new ArrayBufferWriter<byte>();
        var rest = signature;
        try
        {
            if (form == SignatureForm.Type) Type(walked, ref rest, entities);
            else Member(walked, ref rest, entities);
        }
        catch (BadImageFormatException)
        {
            walked.ResetWrittenCount();
            rest = signature;
        }
        // What follows a signature's end, or all of one that could not be walked.
        walked.Write(rest.ReadBytes(rest.RemainingBytes));
        Number(content, walked.WrittenCount);
        content.Write(walked.WrittenSpan);
    }

    private static void Member(IBufferWriter<byte> content, ref BlobReader signature, IEntityFingerprinter entities)
    {
        var header = Byte(content, ref signature);
        switch (header & 0xF)
        {
            case Field:
                Type(content, ref signature, entities);
                break;
            case Locals or MethodInstantiation:
                Types(content, ref signature, entities, Compressed(content, ref signature));
                break;
            default:
                // A method's or a property's: its parameters, and before them its return type.
                if ((header & Generic) != 0) Compressed(content, ref signature);
                Types(content, ref signature, entities, Compressed(content, ref signature) + 1);
                break;
        }
    }

    private static void Types(IBufferWriter<byte> content, ref BlobReader signature, IEntityFingerprinter entities, int count)
    {
        for (var index = 0; index < count; index++) Type(content, ref signature, entities);
    }

    private static void Type(IBufferWriter<byte> content, ref BlobReader signature, IEntityFingerprinter entities)
    {
        while (true)
        {
            switch ((SignatureElement)Byte(content, ref signature))
            {
                // What comes before a type.
                case SignatureElement.Pointer or SignatureElement.ByReference or SignatureElement.Vector or
                    SignatureElement.Sentinel or SignatureElement.Pinned:
                    continue;
                case SignatureElement.RequiredModifier or SignatureElement.OptionalModifier:
                    Entity(content, ref signature, entities);
                    continue;
                case SignatureElement.ValueType or SignatureElement.Class:
                    Entity(content, ref signature, entities);
                    return;
                case SignatureElement.TypeParameter or SignatureElement.MethodParameter:
                    Compressed(content, ref signature);
                    return;
                case SignatureElement.Array:
                    Type(content, ref signature, entities);
                    Compressed(content, ref signature); // rank
                    Numbers(content, ref signature); // sizes
                    Numbers(content, ref signature); // lower bounds
                    return;
                case SignatureElement.GenericInstance:
                    Byte(content, ref signature); // class or value type
                    Entity(content, ref signature, entities);
                    Types(content, ref signature, entities, Compressed(content, ref signature));
                    return;
                case SignatureElement.FunctionPointer:
                    Member(content, ref signature, entities);
                    return;
                default:
                    return;
            }
        }
    }

    private static void Numbers(IBufferWriter<byte> content, ref BlobReader signature)
    {
        var count = Compressed(content, ref signature);
        for (var index = 0; index < count; index++) Compressed(content, ref signature);
    }

    private static byte Byte(IBufferWriter<byte> content, ref BlobReader signature)
    {
        var value = signature.ReadByte();
        content.Write([value]);
        return value;
    }

    private static int Compressed(IBufferWriter<byte> content, ref BlobReader signature)
    {
        var value = signature.ReadCompressedInteger();
        Number(content, value);
        return value;
    }

    private static void Entity(IBufferWriter<byte> content, ref BlobReader signature, IEntityFingerprinter entities)
    {
        BinaryPrimitives.WriteUInt128LittleEndian(content.GetSpan(16), entities.Fingerprint(signature.ReadTypeHandle()));
        content.Advance(16);
    }

    private static void Number(IBufferWriter<byte> content, int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(content.GetSpan(4), value);
        content.Advance(4);
    }

    // The element types that something follows (ECMA-335 II.23.1.16).
    private enum SignatureElement : byte
    {
        Pointer = 0x0F,
        ByReference = 0x10,
        ValueType = 0x11,
        Class = 0x12,
        TypeParameter = 0x13,
        Array = 0x14,
        GenericInstance = 0x15,
        FunctionPointer = 0x1B,
        Vector = 0x1D,
        MethodParameter = 0x1E,
        RequiredModifier = 0x1F,
        OptionalModifier = 0x20,
        Sentinel = 0x41,
        Pinned = 0x45,
    }
}
