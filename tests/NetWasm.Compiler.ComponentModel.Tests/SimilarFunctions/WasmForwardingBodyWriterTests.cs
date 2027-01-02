// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmForwardingBodyWriterTests
{
    // The constants are copied as they are written, whatever their type or encoding.
    [Fact]
    public void HandsOverItsArgumentsItsSlotAndItsConstants()
    {
        byte[] constant = [0x44, 1, 2, 3, 4, 5, 6, 0xf8, 0x7f];
        var copy = new WasmFunctionCopy(0, default, [new(0, 9, 0x44, 0)]);
        var shared = new WasmSharedFunction(new(0, [copy]), 2, [], [0], [1]);

        var body = new WasmForwardingBodyWriter().Write(constant, shared, copy, 200, 300);

        Assert.Equal(Content(Body([], Get(0), Get(1), Const(200), constant, Call(300))), body);
    }

    [Fact]
    public void ACopyWithNothingOfItsOwnOnlyCalls()
    {
        var copy = new WasmFunctionCopy(0, default, []);

        var body = new WasmForwardingBodyWriter().Write([], new(new(0, [copy]), 0, [], [], []), copy, null, 3);

        Assert.Equal(Content(Body([], Call(3))), body);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var writer = new WasmForwardingBodyWriter();
        var copy = new WasmFunctionCopy(0, default, []);
        var shared = new WasmSharedFunction(new(0, [copy]), 0, [], [], []);
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, shared, copy, null, 0));
        Assert.Throws<ArgumentNullException>(() => writer.Write([], null!, copy, null, 0));
        Assert.Throws<ArgumentNullException>(() => writer.Write([], shared, null!, null, 0));
    }
}
