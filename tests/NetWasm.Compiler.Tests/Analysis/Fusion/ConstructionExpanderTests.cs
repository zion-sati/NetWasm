// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ConstructionExpanderTests
{
    private static readonly MethodInstanceModel Creation = Constructor(7) with { CreatesOnly = true };
    private readonly ConstructionExpander _expander = new(new Creations());

    // The arguments leave the stack last first, and the constructor gets them in their order.
    [Fact]
    public void AConstructionIsACreationAndACallOfTheConstructor()
    {
        var constructor = Constructor(1, Int32, Other);
        var construction = new CilInstruction(20, 25, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)) { SequencePointOffset = 12 };

        var (code, call, locals) = _expander.Expand(construction, constructor, 3);

        Assert.Equal(
        [
            (CilOperation.StoreLocal, new CilOperand.Index(4)),
            (CilOperation.StoreLocal, new CilOperand.Index(3)),
            (CilOperation.NewObject, new CilOperand.MethodInstance(Creation)),
            (CilOperation.StoreLocal, new CilOperand.Index(5)),
            (CilOperation.LoadLocal, new CilOperand.Index(5)),
            (CilOperation.LoadLocal, new CilOperand.Index(3)),
            (CilOperation.LoadLocal, new CilOperand.Index(4)),
            (CilOperation.Call, new CilOperand.MethodInstance(constructor)),
            (CilOperation.LoadLocal, new CilOperand.Index(5)),
        ],
        code.Select(static instruction => (instruction.Operation, instruction.Operand)).ToArray<(CilOperation, CilOperand)>());
        Assert.Equal(7, call);
        // What can throw reports the line of the newobj.
        Assert.Equal([12, 12], new[] { code[2], code[7] }.Select(static instruction => instruction.SequencePointOffset!.Value));
        Assert.Equal([Int32, Other, Pair], locals);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var construction = new CilInstruction(0, 1, CilOperation.NewObject, new CilOperand.None());
        Assert.Throws<ArgumentNullException>(() => new ConstructionExpander(null!));
        Assert.Throws<ArgumentNullException>(() => _expander.Expand(null!, Constructor(1), 0));
        Assert.Throws<ArgumentNullException>(() => _expander.Expand(construction, null!, 0));
    }

    private sealed class Creations : IObjectCreationMethodResolver
    {
        public MethodInstanceModel Resolve(CliTypeIdentity type) => Creation with { DeclaringType = type };
    }
}
