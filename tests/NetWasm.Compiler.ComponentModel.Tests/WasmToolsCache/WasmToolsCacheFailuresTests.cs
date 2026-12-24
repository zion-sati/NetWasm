// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel.Tests.WasmToolsCache;

public sealed class WasmToolsCacheFailuresTests
{
    [Theory]
    [InlineData(typeof(IOException), true)]
    [InlineData(typeof(FileNotFoundException), true)]
    [InlineData(typeof(UnauthorizedAccessException), true)]
    [InlineData(typeof(InvalidOperationException), false)]
    public void AFailureOfTheFileSystemIsOneAFileOperationCanMeet(Type type, bool expected) =>
        Assert.Equal(expected, WasmToolsCacheFailures.IsFileSystemFailure((Exception)Activator.CreateInstance(type)!));

    [Fact]
    public void ToleratingAnActionThatSucceedsReportsIt()
    {
        var ran = false;

        Assert.True(WasmToolsCacheFailures.Tolerate(() => ran = true));
        Assert.True(ran);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public void ToleratingAnActionThatFailsOnTheFileSystemReportsIt(Type type) =>
        Assert.False(WasmToolsCacheFailures.Tolerate(() => throw (Exception)Activator.CreateInstance(type)!));

    [Fact]
    public void AnyOtherFailureIsNotTolerated() =>
        Assert.Throws<InvalidOperationException>(() => WasmToolsCacheFailures.Tolerate(() => throw new InvalidOperationException()));
}
