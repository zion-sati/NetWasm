// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// What a splice makes from an instruction keeps where it came from and reports the line it reported: a return folded
// into the branch to a shared epilogue reports the epilogue's sequence point through later rewrites.
public sealed class RenumberedInstructionsTests
{
    [Fact]
    public void ASplicedInstructionKeepsItsSourceAndItsLine()
    {
        var method = new MethodDefinitionModel(new(new("splice"), 0x06000001), new(new("splice"), 0x02000001), "M", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var body = new CilMethodBody(method, 1, [],
        [
            new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None()),
            new CilInstruction(1, 2, CilOperation.Return, new CilOperand.None())
            {
                OriginalOffset = 10,
                SequencePointOffset = 20,
            },
        ]);

        var spliced = RenumberedInstructions.Splice(body,
        [
            [body.Instructions[0]],
            [new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None()), body.Instructions[1]],
        ]);

        Assert.Equal([0, 10, 10], spliced.Instructions.Select(instruction => instruction.SourceOffset));
        Assert.Equal([0, 20, 20], spliced.Instructions.Select(instruction => instruction.LineOffset));
    }

    // A rewrite that moves or copies code hands the body's own instructions over for another one's place.
    [Fact]
    public void AnInstructionPutInAnothersPlaceReportsTheLineItWasAt()
    {
        var method = new MethodDefinitionModel(new(new("splice"), 0x06000001), new(new("splice"), 0x02000001), "M", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        CilInstruction Nop(int offset) => new(offset, offset + 1, CilOperation.Nop, new CilOperand.None()) { OriginalOffset = offset * 10 };
        var body = new CilMethodBody(method, 1, [],
            [Nop(0), Nop(1), Nop(2) with { SequencePointOffset = 25 }, Nop(3) with { Operation = CilOperation.Return }]);

        var spliced = RenumberedInstructions.Splice(body,
        [
            [body.Instructions[2], body.Instructions[1], body.Instructions[0], Nop(1)],
            [],
            [body.Instructions[1]],
            [body.Instructions[3]],
        ]);

        // Code put ahead of the body reports a line of its own as well.
        var entered = RenumberedInstructions.Splice(body, [.. body.Instructions.Select(static instruction => new List<CilInstruction> { instruction })],
            [Nop(0) with { SequencePointOffset = 20 }, body.Instructions[1], Nop(1)]);

        Assert.Equal([20, 10, 0, 0, 10, 25, 30], entered.Instructions.Select(static instruction => instruction.LineOffset));
        Assert.Equal([25, 10, 0, 0, 10, 30], spliced.Instructions.Select(static instruction => instruction.LineOffset));
        Assert.Equal([0, 0, 0, 0, 20, 30], spliced.Instructions.Select(static instruction => instruction.SourceOffset));
    }

    [Fact]
    public void ASplicedInstructionAndAnEntryInstructionKeepTheirCallSites()
    {
        var method = new MethodDefinitionModel(new(new("splice"), 0x06000001), new(new("splice"), 0x02000001), "M", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var call = new CilInstruction(0, 1, CilOperation.Call, new CilOperand.None()) { CallSite = 7 };
        var body = new CilMethodBody(method, 1, [], [call, new CilInstruction(1, 2, CilOperation.Return, new CilOperand.None())]);

        var spliced = RenumberedInstructions.Splice(body, [[call, call], [body.Instructions[1]]], [call with { CallSite = 9 }]);

        Assert.Equal([9, 7, 7, 0], spliced.Instructions.Select(instruction => instruction.CallSite));
    }

    // A leave may not enter a protected block. Where the code between its target and one goes, as a copy nothing reads does,
    // a nop stays for it to go to; a place no branch goes to needs none, nor does code ahead of anything else.
    [Theory]
    [InlineData("gone", 1)]
    [InlineData("rest", 1)]
    [InlineData("before", 0)]
    public void ABranchToCodeThatWentStaysOutsideTheProtectedBlockAfterIt(string target, int nops)
    {
        var code = new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, target)
            .Label("before").Ld(3).Store(0)
            .Label("gone").Load(0).Label("rest").Store(1)
            .Label("try").Ld(9).Arg(0).Op(CilOperation.Divide).Store(2).Go(CilOperation.Leave, "after")
            .Label("handler").Op(CilOperation.EndFinally)
            .Label("after").Load(0).Store(1).Load(2).Op(CilOperation.Return);
        var body = code.Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4], static code =>
            [new(CilExceptionRegionKind.Finally, code["try"], code["handler"] - code["try"], code["handler"], code["after"] - code["handler"], null, null)]);
        int[] dropped = [code["gone"], code["rest"], code["after"], code["after"] + 1];
        List<CilInstruction>[] replacements = [.. body.Instructions.Select((instruction, index) =>
            dropped.Contains(index) ? new List<CilInstruction>() : [instruction])];

        var spliced = RenumberedInstructions.Splice(body, replacements);

        Assert.Equal(nops, spliced.Instructions.Count(static instruction => instruction.Operation == CilOperation.Nop));
        Assert.Equal(body.Instructions.Length - 4 + nops, spliced.Instructions.Length);
        Assert.Empty(replacements[code["rest"]]);
        IntegerCode.Validate(spliced);
        Assert.Equal(3, IntegerCode.Run(spliced, 3, 0, 0));
    }
}
