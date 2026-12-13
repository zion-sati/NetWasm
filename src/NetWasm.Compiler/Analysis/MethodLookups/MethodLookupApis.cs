// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

internal static class MethodLookupApis
{
    // Type.GetMethod(string, BindingFlags, Binder?, Type[], ParameterModifier[]?), the lookup RuntimeTypeMethodLookupReducer
    // answers.
    internal static bool IsLookup(MethodInstanceModel method) =>
        method.Definition is { Name: "GetMethod", IsStatic: false } &&
        method.DeclaringType.FullName == "System.Type" &&
        method.Signature.ParameterSignatureTypes is [_, { FullName: "System.Reflection.BindingFlags" }, _, _, _];
}
