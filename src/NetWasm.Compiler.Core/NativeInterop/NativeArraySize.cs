// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.NativeInterop;

// How many elements an array native code passes has: SizeConst and the value of the parameter SizeParamIndex names.
public readonly record struct NativeArraySize(int Constant, int? Parameter)
{
    // An array whose [MarshalAs] gives no size has one element, as on desktop .NET.
    public static NativeArraySize Unspecified => new(1, null);
}
