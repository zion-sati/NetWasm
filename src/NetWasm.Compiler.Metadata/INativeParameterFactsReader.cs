// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata;

public interface INativeParameterFactsReader
{
    // What a native import's parameters say: each one's [In] and [Out] flow, the native type of the result and of each
    // parameter that [MarshalAs] names, and whether any marshalling descriptor is beyond what the stubs express.
    // parameterCount: how many parameters the method's signature declares.
    NativeParameterFacts Read(MetadataReader metadata, MethodDefinition method, int parameterCount);
}

public sealed record NativeParameterFacts(
    NativeParameterFlows Flows,
    NativeMarshalAsTypes MarshalAs,
    bool HasMarshalling);
