// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IClosedTypePropertyAnswerer
{
    // What .NET reports for the System.Type property (get_IsValueType, get_IsEnum, get_IsGenericType, get_IsPrimitive
    // or get_IsByRefLike) of a type with no generic parameters in its identity.
    bool Answer(string property, CliTypeIdentity type);
}
