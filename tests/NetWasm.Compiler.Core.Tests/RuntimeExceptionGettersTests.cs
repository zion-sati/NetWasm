// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class RuntimeExceptionGettersTests
{
    // A System library without a check's exception fails the build naming the check.
    [Fact]
    public void ACheckNamesItsKindAsTheFeature() => Assert.Equal("an implicit NullReference check",
        RuntimeExceptionGetters.Feature(ManagedExceptionKind.NullReference));

    [Theory]
    [InlineData(ManagedExceptionKind.NullReference, "GetNullReferenceException", false)]
    [InlineData(ManagedExceptionKind.JSException, "GetJSException", false)]
    [InlineData(ManagedExceptionKind.DispatchMiss, "ReportDispatchMiss", true)]
    public void AKindHasItsGetterAndItsTag(ManagedExceptionKind kind, string method, bool stops)
    {
        Assert.Equal(method, RuntimeExceptionGetters.MethodName(kind));
        Assert.Equal(stops, RuntimeExceptionGetters.Stops(kind));
        Assert.InRange(RuntimeExceptionGetters.Tag(kind), 1, RuntimeExceptionGetters.TagLimit - 1);
        Assert.Equal(kind, RuntimeExceptionGetters.KindOf(RuntimeExceptionGetters.Tag(kind)));
    }
}
