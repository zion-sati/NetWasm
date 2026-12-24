// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeStringFieldPlannerTests
{
    private static NativeStringFieldPlanner Planner() => new();

    [Theory]
    [InlineData(null, false, null, nameof(NativeReferenceKind.Utf8Pointer), 0, 8, 8)]
    [InlineData(null, true, null, nameof(NativeReferenceKind.Utf16Pointer), 0, 8, 8)]
    [InlineData(UnmanagedType.LPStr, true, null, nameof(NativeReferenceKind.Utf8Pointer), 0, 8, 8)]
    [InlineData(UnmanagedType.LPUTF8Str, true, null, nameof(NativeReferenceKind.Utf8Pointer), 0, 8, 8)]
    [InlineData(UnmanagedType.LPWStr, false, null, nameof(NativeReferenceKind.Utf16Pointer), 0, 8, 8)]
    [InlineData(UnmanagedType.LPTStr, false, null, nameof(NativeReferenceKind.Utf16Pointer), 0, 8, 8)]
    [InlineData(UnmanagedType.ByValTStr, false, 5, nameof(NativeReferenceKind.Utf8Inline), 5, 5, 1)]
    [InlineData(UnmanagedType.ByValTStr, true, 5, nameof(NativeReferenceKind.Utf16Inline), 5, 10, 2)]
    [InlineData(UnmanagedType.ByValTStr, true, 0, null, 0, 0, 0)]
    [InlineData(UnmanagedType.ByValTStr, true, null, null, 0, 0, 0)]
    [InlineData(UnmanagedType.BStr, false, null, null, 0, 0, 0)]
    public void AStringIsAPointerOrInlineCharacters(UnmanagedType? marshalAs, bool unicode, int? count, string? kind, int characters,
        int size, int alignment)
    {
        var planned = Reference(Planner().Plan(Declared(Text, marshalAs, unicode, count), Pass(8), new FixedTypePlanner(null)));

        Assert.Equal(kind, planned?.Kind.ToString());
        Assert.Equal((characters, size, alignment), (planned?.Count ?? 0, planned?.Size ?? 0, planned?.Alignment ?? 0));
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var types = new FixedTypePlanner(null);
        Assert.Throws<ArgumentNullException>("field", () => Planner().Plan(null!, Pass(), types));
        Assert.Throws<ArgumentNullException>("pass", () => Planner().Plan(Declared(I4), null!, types));
    }
}
