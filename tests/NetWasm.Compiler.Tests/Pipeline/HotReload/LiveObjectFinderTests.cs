// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class LiveObjectFinderTests
{
    [Fact]
    public void NeedsTheCode() => Assert.Throws<ArgumentNullException>("code", () => new LiveObjectFinder().Find(null!));

    // The body of a loop: it reads the first local, gives it what the second holds, and gives the second an object of the app. The first
    // holds that object in the third round only. The third local never does.
    [Fact]
    public void ALocalMayTakeTheObjectAfterTheCodeThatReadsIt()
    {
        var code = new InitialValueCode(
            [
                Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
                Instruction(1, CilOperation.Pop, new CilOperand.None()),
                Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(1)),
                Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(0)),
                Instruction(4, CilOperation.LoadStaticField, new CilOperand.None()),
                Instruction(5, CilOperation.StoreLocal, new CilOperand.Index(1)),
                Instruction(6, CilOperation.LoadLocal, new CilOperand.Index(2)),
            ],
            [[], [new(0, CliValueKind.ManagedReference)], [], [new(2, CliValueKind.ManagedReference)], [], [new(4, CliValueKind.ManagedReference)], []]);

        Assert.Equal([0, 1, 2, 3, 4, 5], new LiveObjectFinder().Find(code).Order());
    }

    private static CilInstruction Instruction(int offset, CilOperation operation, CilOperand operand) => new(offset, offset + 1, operation, operand);
}
