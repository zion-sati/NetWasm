// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmLoopBodyWriterTests
{
    private static readonly WasmFunctionSignature NoValues = new([], []);
    private readonly WasmLoopBodyWriter _writer = new();

    [Fact]
    public void WritesAnExitAnInsertionAndARemoval()
    {
        // A body without locals: nop; br_if 1; drop; end
        byte[] module = [0x00, 0x01, BrIf, 0x01, Drop, End];
        WasmBodyInstruction[] instructions = [new(1, 2, 0x01), new(2, 4, BrIf), new(4, 5, Drop), new(5, 6, End)];
        var plan = new WasmLoopBodyPlan(
            new() { [2] = new(1, []) }, new() { [5] = [0x01, 0x01] }, new() { [4] = 5 }, new(Exits: 1));

        var written = _writer.Write(module, new(0, module.Length), instructions, NoValues, plan);

        Assert.Equal([0x00, 0x01, If, Empty, Br, 0x02, End, 0x01, 0x01, End], written);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var plan = new WasmLoopBodyPlan([], [], [], default);
        Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, default, [], NoValues, plan));
        Assert.Throws<ArgumentNullException>(() => _writer.Write([], default, null!, NoValues, plan));
        Assert.Throws<ArgumentNullException>(() => _writer.Write([], default, [], null!, plan));
        Assert.Throws<ArgumentNullException>(() => _writer.Write([], default, [], NoValues, null!));
    }
}
