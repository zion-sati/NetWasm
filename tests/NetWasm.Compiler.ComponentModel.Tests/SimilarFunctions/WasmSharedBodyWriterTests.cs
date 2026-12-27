// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmSharedBodyWriterTests
{
    private static readonly byte[] OneLocal = [1, 1, I32];

    // Parameter 0 stays; the slot is parameter 1, the constant parameter 2, and the local moves from 1 to 3.
    [Fact]
    public void PlacesThatDifferReadTheirParametersAndTheLocalsMove()
    {
        var shared = Write(1,
            Body(OneLocal, Get(0), Const(5), [Add], Tee(1), Call(1), Set(1), Const(7), Get(1), [Add], Call(2)),
            Body(OneLocal, Get(0), Const(6), [Add], Tee(1), Call(3), Set(1), Const(7), Get(1), [Add], Call(4)));

        Assert.Equal(Content(Body(OneLocal,
            Get(0), Get(2), [Add], Tee(3), Get(1), CallIndirect(0, 9), Set(3), Const(7), Get(3), [Add],
            Get(1), Const(1), [Add], CallIndirect(0, 9))), shared);
    }

    // Without a slot the constants follow the parameters at once, and the calls stay direct.
    [Fact]
    public void ConstantsAloneTakeNoSlot()
    {
        var shared = Write(1, Body([], Const(1), Const64(2), [Drop], Call(1)), Body([], Const(3), Const64(4), [Drop], Call(1)));

        Assert.Equal(Content(Body([], Get(1), Get(2), [Drop], Call(1))), shared);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var writer = new WasmSharedBodyWriter();
        var shared = new WasmSharedFunction(new(0, []), 0, [], [], []);
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, shared, [], 0));
        Assert.Throws<ArgumentNullException>(() => writer.Write([], null!, [], 0));
        Assert.Throws<ArgumentNullException>(() => writer.Write([], shared, null!, 0));
    }

    private static byte[] Write(int parameters, params byte[][] bodies)
    {
        (uint, byte[])[] functions = [.. bodies.Select(body => (0u, body))];
        uint[] types = [0, 0, 0, 0, 0];
        var module = FunctionModule(functions);
        var similar = Assert.Single(new WasmSimilarFunctionFinder(new WasmFunctionShapeReader()).Find(module, types));
        return new WasmSharedBodyWriter().Write(module, new WasmSharedFunctionPlanner().Plan(similar, parameters), types, 9);
    }
}
