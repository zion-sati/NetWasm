// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones.Exceptions;
using NetWasm.Compiler.Tests.Analysis;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones.Exceptions;

public sealed class LibraryThrowStopperTests
{
    [Fact]
    public void AThrowOfTheLibraryMakesNothingAndStops()
    {
        var body = Body(CoreLibrary.Name, CilOperation.LoadInt32, CilOperation.LoadString, CilOperation.LoadString, CilOperation.NewObject, CilOperation.Throw,
            CilOperation.NewObject, CilOperation.Throw);

        var read = Stopper().Rewrite(body);

        Assert.Equal([CilOperation.LoadInt32, CilOperation.LoadNull, CilOperation.LoadNull, CilOperation.LoadNull, CilOperation.Throw, CilOperation.LoadNull, CilOperation.Throw],
            read.Instructions.Select(static instruction => instruction.Operation));
        Assert.All([4, 6], index => Assert.IsType<CilOperand.NeverRuns>(read.Instructions[index].Operand));
        Assert.Equal(3, read.MaxStack);
    }

    // The program's own throw is one, and so is one of an object that is already there.
    [Fact]
    public void AnyOtherThrowStays()
    {
        CilMethodBody[] bodies =
        [
            Body("App", CilOperation.LoadString, CilOperation.NewObject, CilOperation.Throw),
            Body(CoreLibrary.Name, CilOperation.LoadLocal, CilOperation.Throw),
            Body(CoreLibrary.Name, CilOperation.NewObject, CilOperation.Return),
        ];

        foreach (var body in bodies) Assert.Same(body, Stopper().Rewrite(body));
        Assert.Throws<ArgumentNullException>("body", () => Stopper().Rewrite(null!));
    }

    // `throw first ? new A() : new B(text)`: the two constructors leave different numbers of values below the exception.
    [Fact]
    public void AThrowOfOneOfTwoExceptionsStays()
    {
        var body = Body(CoreLibrary.Name, CilOperation.NewObject, CilOperation.Branch, CilOperation.LoadString, CilOperation.NewObject, CilOperation.Throw);
        body = body with { Instructions = body.Instructions.SetItem(1, body.Instructions[1] with { Operand = new CilOperand.BranchTarget(4) }) };

        Assert.Same(body, Stopper().Rewrite(body));
        Assert.Throws<ArgumentNullException>("branchTargets", () => new LibraryThrowStopper(null!));
    }

    // One of two texts comes to the constructor: the null that stands for it is there on both ways.
    [Fact]
    public void AThrowWithOneOfTwoTextsStops()
    {
        var body = Body(CoreLibrary.Name, CilOperation.LoadString, CilOperation.Branch, CilOperation.LoadString, CilOperation.NewObject, CilOperation.Throw);
        body = body with { Instructions = body.Instructions.SetItem(1, body.Instructions[1] with { Operand = new CilOperand.BranchTarget(3) }) };

        Assert.Equal([CilOperation.LoadString, CilOperation.Branch, CilOperation.LoadNull, CilOperation.LoadNull, CilOperation.Throw],
            Stopper().Rewrite(body).Instructions.Select(static instruction => instruction.Operation));
    }

    private static LibraryThrowStopper Stopper() => new(new BranchTargetFinder());

    private static CilMethodBody Body(string assembly, params CilOperation[] operations) =>
        new(ValidationTestData.Method() with { DeclaringType = new(new(assembly), 0x02000001) }, 2, [],
            [.. operations.Select(static (operation, index) => new CilInstruction(index, index + 1, operation, new CilOperand.None()))]);
}
