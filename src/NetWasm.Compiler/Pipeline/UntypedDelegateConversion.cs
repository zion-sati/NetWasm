// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

/// <summary>Whether a method converts a delegate and a function pointer without naming the delegate's type.</summary>
internal static class UntypedDelegateConversion
{
    public static bool Is(MethodInstanceModel method) => method is
    {
        DeclaringType.CoreLibFullName: "System.Runtime.InteropServices.Marshal",
        Definition: { GenericArity: 0, Name: "GetFunctionPointerForDelegate" or "GetDelegateForFunctionPointer" },
    };
}
