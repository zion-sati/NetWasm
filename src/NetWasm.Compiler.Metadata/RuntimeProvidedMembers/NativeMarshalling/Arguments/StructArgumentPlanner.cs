// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;

// A struct parameter the declaration lowered to its native copy, by value or by reference.
internal sealed class StructArgumentPlanner(INativeStructCopierResolver copiers) : INativeArgumentPlanner
{
    private readonly INativeStructCopierResolver _copiers = copiers ?? throw new ArgumentNullException(nameof(copiers));

    public NativeArgumentStreams? Plan(NativeArgumentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var value = request.Referent ?? request.Type;
        return !NativeMarshallingStubSignature.IsStruct(value) || request.Native.Equals(request.Type)
            ? null
            : StructArgumentMarshaller.Plan(request.Argument, _copiers.Resolve(value, request.Attributes, request.Method), request.Native,
                request.Referent is not null, request.GoesIn, request.ComesBack);
    }
}
