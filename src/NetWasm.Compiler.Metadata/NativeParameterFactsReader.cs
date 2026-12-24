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
    public NativeParameterFacts Read(MetadataReader metadata, MethodDefinition method, int parameterCount)
    {
        var hasMarshalling = false;
        var flows = new NativeParameterFlow[parameterCount];
        var marshalAs = new UnmanagedType?[flows.Length];
        UnmanagedType? resultMarshalAs = null;
        foreach (var parameterHandle in method.GetParameters())
        {
            var parameter = metadata.GetParameter(parameterHandle);
            var descriptor = parameter.GetMarshallingDescriptor();
            UnmanagedType? native = null;
            if (!descriptor.IsNil)
            {
                // A descriptor of one native type the stubs know is recorded; anything longer (an array's size, a
                // custom marshaler) or unknown is runtime marshalling NetWasm does not have.
                var blob = metadata.GetBlobReader(descriptor);
                if (blob.Length == 1 && (UnmanagedType)blob.ReadByte() is var type && NativeMarshalAsTypes.IsExpressible(type))
                    native = type;
                else
                    hasMarshalling = true;
            }
            if (parameter.SequenceNumber == 0)
            {
                resultMarshalAs = native;
            }
            // Sequence 0 is the result; parameters count from 1.
            if (parameter.SequenceNumber > 0 && parameter.SequenceNumber <= flows.Length)
            {
                marshalAs[parameter.SequenceNumber - 1] = native;
                flows[parameter.SequenceNumber - 1] =
                    ((parameter.Attributes & ParameterAttributes.In) != 0 ? NativeParameterFlow.In : NativeParameterFlow.None) |
                    ((parameter.Attributes & ParameterAttributes.Out) != 0 ? NativeParameterFlow.Out : NativeParameterFlow.None);
            }
        }
        return new(
            new([.. flows]),
            resultMarshalAs is null && marshalAs.All(type => type is null)
                ? NativeMarshalAsTypes.None
                : new(resultMarshalAs, [.. marshalAs]),
            hasMarshalling);
    }
}
