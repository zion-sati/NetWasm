// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using static NetWasm.Compiler.Wasm.Tests.AsyncExports.AsyncExportFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AsyncExports;

public sealed class AsyncExportFrameTests
{
    // Each of the wrapper's locals follows the one before it.
    [Fact]
    public void TheLocalsFollowTheTask()
    {
        var frame = Frame();

        Assert.Equal([11, 12, 13, 14, 15, 16, 17, 18, 19],
        [
            frame.HandleLocal, frame.RootFrameLocal, frame.ValueFrameLocal, frame.FinalizerExceptionLocal, frame.ExceptionFrameLocal,
            frame.ArgumentFrameLocal, frame.TemporaryI4, frame.ObjectTemporary, frame.ArgumentLocal,
        ]);
    }

    [Fact]
    public void TheConvertedFrameTakesTheReferencesPlaceWithoutAny()
    {
        Assert.Equal(16, Frame().ConvertedFrameLocal);
        Assert.Equal(20, Frame(new Dictionary<int, AsyncExportReference> { [0] = new(Text, 0) }).ConvertedFrameLocal);
    }
}
