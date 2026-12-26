// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Core.Tests.NativeInterop;

// A declaration's [MarshalAs] types compare by value, the result and each parameter in order, and equal ones hash alike.
public sealed class NativeMarshalAsTypesTests
{
    [Fact]
    public void TypesCompareAndHashByValue()
    {
        var types = new NativeMarshalAsTypes(UnmanagedType.I1, [UnmanagedType.Bool, null]);
        var same = new NativeMarshalAsTypes(UnmanagedType.I1, [UnmanagedType.Bool, null]);

        Assert.Equal(types, same);
        Assert.Equal(types.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(types, new NativeMarshalAsTypes(UnmanagedType.U1, [UnmanagedType.Bool, null]));
        Assert.NotEqual(types, new NativeMarshalAsTypes(UnmanagedType.I1, [UnmanagedType.I1, null]));
        Assert.NotEqual(types, types with { ArrayElements = [null, UnmanagedType.U2] });
        Assert.Equal(types with { ArrayElements = [null, UnmanagedType.U2] }, same with { ArrayElements = [null, UnmanagedType.U2] });
        Assert.NotEqual(types, types with { ArraySizes = [new(2, 1)] });
        Assert.Equal(types with { ArraySizes = [new(2, 1)] }, same with { ArraySizes = [new(2, 1)] });
        Assert.Equal((types with { ArraySizes = [new(2, 1)] }).GetHashCode(), (same with { ArraySizes = [new(2, 1)] }).GetHashCode());
        Assert.Equal((types with { ArrayElements = [null, UnmanagedType.U2] }).GetHashCode(),
            (same with { ArrayElements = [null, UnmanagedType.U2] }).GetHashCode());
        Assert.False(types.Equals(null));
        Assert.Equal(NativeMarshalAsTypes.None.GetHashCode(), new NativeMarshalAsTypes(null, []).GetHashCode());
    }

    // A parameter beyond the recorded element types, as every one of a declaration without arrays is, names none.
    [Fact]
    public void AnArrayElementIsNullWhereNoneIsRecorded()
    {
        var types = new NativeMarshalAsTypes(null, [UnmanagedType.LPArray, null]) { ArrayElements = [UnmanagedType.U2] };

        Assert.Equal(UnmanagedType.U2, types.ArrayElement(0));
        Assert.Null(types.ArrayElement(1));
        Assert.Null(NativeMarshalAsTypes.None.ArrayElement(0));
    }
}
