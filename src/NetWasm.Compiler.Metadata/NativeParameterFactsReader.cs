// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata;

public sealed class NativeParameterFactsReader : INativeParameterFactsReader
{
    // NATIVE_TYPE_MAX: an array descriptor that names no element type.
    private const byte NoElementType = 0x50;

    public NativeParameterFacts Read(MetadataReader metadata, MethodDefinition method, int parameterCount)
    {
        var hasMarshalling = false;
        var flows = new NativeParameterFlow[parameterCount];
        var marshalAs = new UnmanagedType?[flows.Length];
        var arrayElements = new UnmanagedType?[flows.Length];
        var arraySizes = Enumerable.Repeat(NativeArraySize.Unspecified, flows.Length).ToArray();
        UnmanagedType? resultMarshalAs = null;
        foreach (var parameterHandle in method.GetParameters())
        {
            var parameter = metadata.GetParameter(parameterHandle);
            var descriptor = parameter.GetMarshallingDescriptor();
            UnmanagedType? native = null;
            UnmanagedType? arrayElement = null;
            var arraySize = NativeArraySize.Unspecified;
            if (!descriptor.IsNil)
            {
                // A descriptor of one native type the stubs know is recorded, and an array parameter's with its
                // element type and size; anything longer (a custom marshaler) or unknown is runtime marshalling NetWasm
                // does not have.
                var blob = metadata.GetBlobReader(descriptor);
                var type = (UnmanagedType)blob.ReadByte();
                if (blob.Length == 1 && NativeMarshalAsTypes.IsExpressible(type))
                {
                    native = type;
                }
                else if (type == UnmanagedType.LPArray && parameter.SequenceNumber > 0)
                {
                    native = type;
                    arrayElement = blob.RemainingBytes > 0 && blob.ReadByte() is var element && element != NoElementType
                        ? (UnmanagedType)element
                        : null;
                    arraySize = Size(ref blob);
                }
                else
                {
                    hasMarshalling = true;
                }
            }
            if (parameter.SequenceNumber == 0)
            {
                resultMarshalAs = native;
            }
            // Sequence 0 is the result; parameters count from 1.
            if (parameter.SequenceNumber > 0 && parameter.SequenceNumber <= flows.Length)
            {
                marshalAs[parameter.SequenceNumber - 1] = native;
                arrayElements[parameter.SequenceNumber - 1] = arrayElement;
                arraySizes[parameter.SequenceNumber - 1] = arraySize;
                flows[parameter.SequenceNumber - 1] =
                    ((parameter.Attributes & ParameterAttributes.In) != 0 ? NativeParameterFlow.In : NativeParameterFlow.None) |
                    ((parameter.Attributes & ParameterAttributes.Out) != 0 ? NativeParameterFlow.Out : NativeParameterFlow.None);
            }
        }
        return new(
            new([.. flows]),
            resultMarshalAs is null && marshalAs.All(type => type is null)
                ? NativeMarshalAsTypes.None
                : new(resultMarshalAs, [.. marshalAs])
                {
                    ArrayElements = arrayElements.All(type => type is null) ? [] : [.. arrayElements],
                    ArraySizes = arraySizes.All(size => size == NativeArraySize.Unspecified) ? [] : [.. arraySizes],
                },
            hasMarshalling);
    }

    // ECMA-335 II.23.4's ParamNum and NumElem, then flags whose first bit says ParamNum is given; without flags it is.
    private static NativeArraySize Size(ref BlobReader blob)
    {
        if (blob.RemainingBytes == 0) return NativeArraySize.Unspecified;
        var parameter = blob.ReadCompressedInteger();
        var constant = blob.RemainingBytes > 0 ? blob.ReadCompressedInteger() : 0;
        var hasParameter = blob.RemainingBytes == 0 || (blob.ReadCompressedInteger() & 1) != 0;
        return new(constant, hasParameter ? parameter : null);
    }
}
