// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Reads each parameter's [JSMarshalAs<T>] marker and the result's (sequence 0).
internal interface IJSMarshalAsReader
{
    JavaScriptMarshalAs Read(MetadataReader reader, MethodDefinition method, int count);
}
