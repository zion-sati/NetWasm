// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// A marshalling stub's streams: each parameter's, in order, and its result's.
internal sealed record NativeStubStreams(ImmutableArray<NativeArgumentStreams> Arguments, NativeResultStreams Result)
{
    // An assembly without runtime marshalling passes every value as it is, a bool or char included.
    public static NativeStubStreams Unconverted(MethodSignatureModel signature) => new(
        [.. signature.ParameterSignatureTypes.Select((_, index) => PassThroughArgumentMarshaller.Plan(index))],
        ValueResultMarshaller.Plan(signature.ReturnSignatureType));
}
