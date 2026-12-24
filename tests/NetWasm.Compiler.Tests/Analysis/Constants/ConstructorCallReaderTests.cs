// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstructorBlockStateFixture;
using static NonNullTestSupport;

public sealed class ConstructorCallReaderTests
{
    [Fact]
    public void ACallPassesItsArgumentsAndPushesItsResult()
    {
        var reader = new ConstructorCallReader();
        // An instance call: its receiver is its first argument.
        var state = State(failures: null, stack: [ConstructorValue.Other, ConstructorValue.This, ConstructorValue.Other]);
        Assert.Equal((ConstructorValue.This, true), reader.Read(Instruction(CilOperation.Call),
            Method(1, returns: Void, parameters: [Int32], isStatic: false), state));
        Assert.Equal([ConstructorValue.Other], state.Stack);
        // A static call that returns a value, given the object.
        state = State(failures: null, stack: [ConstructorValue.Other, ConstructorValue.MaybeThis]);
        Assert.Equal((ConstructorValue.MaybeThis, true), reader.Read(Instruction(CilOperation.Call), Method(2, parameters: [Object]), state));
        Assert.Equal([ConstructorValue.Other, ConstructorValue.Other], state.Stack);
        // A newobj: its arguments are all that leave, and the new object joins.
        state = State(failures: null, stack: [ConstructorValue.This, ConstructorValue.Other]);
        Assert.Equal((ConstructorValue.Other, false), reader.Read(Instruction(CilOperation.NewObject),
            Method(3, returns: Void, parameters: [Int32], isStatic: false, name: ".ctor"), state));
        Assert.Equal([ConstructorValue.This, ConstructorValue.Other], state.Stack);
        // A call with no arguments has no receiver and leaves the stack alone.
        state = State(failures: null, stack: [ConstructorValue.This]);
        Assert.Equal((ConstructorValue.Other, false), reader.Read(Instruction(CilOperation.Call), Method(4, returns: Void), state));
        Assert.Equal([ConstructorValue.This], state.Stack);
    }

    [Fact]
    public void TheInstructionTheCalleeAndTheStateAreRequired()
    {
        var reader = new ConstructorCallReader();
        var callee = Method(4, returns: Void);
        Assert.Throws<ArgumentNullException>("instruction", () => reader.Read(null!, callee, State(failures: null)));
        Assert.Throws<ArgumentNullException>("callee", () => reader.Read(Instruction(CilOperation.Call), null!, State(failures: null)));
        Assert.Throws<ArgumentNullException>("state", () => reader.Read(Instruction(CilOperation.Call), callee, null!));
    }

    private static CilInstruction Instruction(CilOperation operation) => new(0, 1, operation, new CilOperand.None());
}
