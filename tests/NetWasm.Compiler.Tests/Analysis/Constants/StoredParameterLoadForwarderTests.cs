// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class StoredParameterLoadForwarderTests
{
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    // `p = null; if (p is null)` on an out parameter: the reload reads the constant just stored, and the store stays.
    [Fact]
    public void AConstantStoredThroughAParameterIsTheValueItsReloadReads()
    {
        var body = Rewrite(Stores(Object, Instruction(1, CilOperation.LoadNull)));

        Assert.Equal(CilOperation.StoreObject, body.Instructions[2].Operation);
        Assert.Equal((3, 4, CilOperation.LoadNull), (body.Instructions[3].Offset, body.Instructions[3].NextOffset,
            body.Instructions[3].Operation));
        Assert.Equal(CilOperation.Nop, body.Instructions[4].Operation);
    }

    [Fact]
    public void AnInt32ConstantForwardsToo()
    {
        var body = Rewrite(Stores(Int, Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(7))));

        Assert.Equal(new CilOperand.ConstantI4(7), body.Instructions[3].Operand);
        Assert.Equal(CilOperation.Nop, body.Instructions[4].Operation);
    }

    // stobj truncates to the location's width, so a constant forwards only where the location keeps it whole: within a
    // narrower integer's range, any int32 into a 32-bit location. A native int reloads as another stack kind, so it keeps
    // the reload, as does null stored into a value type.
    [Theory]
    [InlineData("u1", 255, true)]
    [InlineData("u1", 256, false)]
    [InlineData("u1", -1, false)]
    [InlineData("bool", 1, true)]
    [InlineData("i1", -128, true)]
    [InlineData("i1", 128, false)]
    [InlineData("i2", -32_768, true)]
    [InlineData("i2", 32_768, false)]
    [InlineData("u2", 65_535, true)]
    [InlineData("char", 65_536, false)]
    [InlineData("u4", -1, true)]
    [InlineData("nativeint", 1, false)]
    public void AConstantForwardsOnlyWhereTheLocationKeepsItWhole(string type, int constant, bool forwards)
    {
        var location = CliTypeIdentity.Primitive(type, type == "nativeint" ? CliValueKind.NativeInt : CliValueKind.I4);
        var body = Stores(location, Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(constant)));

        var rewritten = Forwarder().Rewrite(body);

        Assert.Equal(forwards, !ReferenceEquals(body, rewritten));
        if (forwards) Assert.Equal(new CilOperand.ConstantI4(constant), rewritten.Instructions[3].Operand);
    }

    // CIL has no stind.u1 or stind.u2, so C# stores a bool, byte or char out parameter through i1 or i2 and reads it back
    // as bool, u1 or char: the same bytes, so the constant forwards where it is within the loaded type's range (what the
    // load extends the stored low bytes to). A load of another size keeps the reload.
    [Theory]
    [InlineData("i1", "bool", 1, true)]
    [InlineData("i1", "u1", 200, true)]
    [InlineData("i1", "u1", -1, false)]
    [InlineData("u1", "i1", 200, false)]
    [InlineData("u1", "i1", -1, true)]
    [InlineData("i2", "char", 65_535, true)]
    [InlineData("i2", "u2", -2, false)]
    [InlineData("i1", "i2", 1, false)]
    [InlineData("i4", "u1", 1, false)]
    public void AConstantForwardsBetweenTypesOfOneSizeWithinTheLoadsRange(string stored, string loaded, int constant, bool forwards)
    {
        var body = Stores(CliTypeIdentity.Primitive(stored, CliValueKind.I4), Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(constant)));
        body = body with
        {
            Instructions = body.Instructions.SetItem(4, body.Instructions[4] with
            {
                Operand = new CilOperand.TypeIdentity(CliTypeIdentity.Primitive(loaded, CliValueKind.I4)),
            }),
        };

        var rewritten = Forwarder().Rewrite(body);

        Assert.Equal(forwards, !ReferenceEquals(body, rewritten));
        if (forwards) Assert.Equal(new CilOperand.ConstantI4(constant), rewritten.Instructions[3].Operand);
    }

    [Fact]
    public void NullStoredIntoAValueTypeKeepsTheReload()
    {
        var body = Stores(CliTypeIdentity.Named(new AssemblyIdentity("Fixture"), "Fixture", "Pair", isValueType: true),
            Instruction(1, CilOperation.LoadNull));

        Assert.Same(body, Forwarder().Rewrite(body));
    }

    // The walk back to the address stops, and the reload stays, where it cannot follow the stack: code no branch reaches
    // after a branch or a throw, a call it cannot resolve, an instruction that pushes two values, a body whose stack runs out, a
    // block two branches enter, and a block at a protected region's boundary (try start and end, handler start and end,
    // filter start).
    [Theory]
    [InlineData("dead code after a branch")]
    [InlineData("dead code after a throw")]
    [InlineData("unresolved call")]
    [InlineData("dup")]
    [InlineData("underflow")]
    [InlineData("two branches")]
    [InlineData("try start")]
    [InlineData("try end")]
    [InlineData("handler start")]
    [InlineData("handler end")]
    [InlineData("filter start")]
    public void TheWalkToTheAddressStopsWhereItCannotFollowTheStack(string shape)
    {
        CilInstruction[] head = shape switch
        {
            "dead code after a branch" =>
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
                Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(6)),
            ],
            "dead code after a throw" =>
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
                Instruction(1, CilOperation.Throw),
            ],
            "unresolved call" =>
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
                Instruction(1, CilOperation.Call),
            ],
            "dup" =>
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
                Instruction(1, CilOperation.Duplicate),
            ],
            "underflow" => [Instruction(0, CilOperation.Nop), Instruction(1, CilOperation.Nop)],
            "two branches" =>
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
                Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
                Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(4)),
            ],
            _ =>
            [
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
                Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(2)),
            ],
        };
        var at = head.Length;
        var body = Body(
        [
            .. head,
            Instruction(at, CilOperation.LoadNull),
            Instruction(at + 1, CilOperation.StoreObject, new CilOperand.TypeIdentity(Object)),
            Instruction(at + 2, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(at + 3, CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)),
            Instruction(at + 4, CilOperation.Return),
        ]) with
        {
            ExceptionRegions = shape switch
            {
                "try start" => [Region(tryOffset: 2, tryLength: 4, handlerOffset: 6, handlerLength: 1)],
                "try end" => [Region(tryOffset: 0, tryLength: 2, handlerOffset: 6, handlerLength: 1)],
                "handler start" => [Region(tryOffset: 0, tryLength: 1, handlerOffset: 2, handlerLength: 4)],
                "handler end" => [Region(tryOffset: 6, tryLength: 1, handlerOffset: 0, handlerLength: 2)],
                "filter start" => [Region(tryOffset: 6, tryLength: 1, handlerOffset: 7, handlerLength: 1, filterOffset: 2)],
                _ => [],
            },
        };

        Assert.Same(body, Forwarder().Rewrite(body));
    }

    [Fact]
    public void ItRejectsAMissingResolverAndBody()
    {
        Assert.Throws<ArgumentNullException>(() => new StoredParameterLoadForwarder(null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new StoredParameterLoadForwarder(new StackEffectResolver(OperandCalledMethodResolver.Instance), null!));
        Assert.Throws<ArgumentNullException>(() => Forwarder().Rewrite(null!));
    }

    private static CilExceptionRegion Region(int tryOffset, int tryLength, int handlerOffset, int handlerLength,
        int? filterOffset = null) =>
        new(filterOffset is null ? CilExceptionRegionKind.Catch : CilExceptionRegionKind.Filter, tryOffset, tryLength,
            handlerOffset, handlerLength, null, filterOffset);

    // The address was pushed before an argument check whose branch alone enters the store's block, around its throw
    // (as `ArgumentNullException.ThrowIfNull` inlined leaves it): the walk goes on past the branch. Something falling into
    // that block as well could bring another address, so then the reload stays.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAddressMayComeFromBeforeAGuardsBranch(bool fallsIn)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(3, fallsIn ? CilOperation.Nop : CilOperation.LoadNull),
            Instruction(4, fallsIn ? CilOperation.Nop : CilOperation.Throw),
            Instruction(5, CilOperation.LoadNull),
            Instruction(6, CilOperation.StoreObject, new CilOperand.TypeIdentity(Object)),
            Instruction(7, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(8, CilOperation.LoadObject, new CilOperand.TypeIdentity(Object)),
            Instruction(9, CilOperation.Return));

        var rewritten = Forwarder().Rewrite(body);

        if (fallsIn)
        {
            Assert.Same(body, rewritten);
            return;
        }
        Assert.Equal(CilOperation.LoadNull, rewritten.Instructions[7].Operation);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[8].Operation);
    }

    // Each case leaves the reload: the value is not a constant, the parameter changes or has its address taken (another
    // address, or a write through it), another path enters between the store and the reload, the reload is another
    // parameter or type, or the store's address does not come from the parameter.
    [Theory]
    [InlineData("local value")]
    [InlineData("starg")]
    [InlineData("ldarga")]
    [InlineData("entered")]
    [InlineData("other parameter")]
    [InlineData("other type")]
    [InlineData("address from a local")]
    public void LeavesTheReloadWhenItCannotProveTheValue(string shape)
    {
        var value = shape == "local value"
            ? Instruction(1, CilOperation.LoadLocal, new CilOperand.Index(0))
            : Instruction(1, CilOperation.LoadNull);
        var instructions = Stores(Object, value).Instructions.ToList();
        switch (shape)
        {
            case "starg" or "ldarga":
                instructions.AddRange(
                [
                    Instruction(10, shape == "starg" ? CilOperation.LoadNull : CilOperation.LoadArgumentAddress,
                        shape == "starg" ? null : new CilOperand.Index(1)),
                    Instruction(11, shape == "starg" ? CilOperation.StoreArgument : CilOperation.Pop,
                        shape == "starg" ? new CilOperand.Index(1) : null),
                ]);
                break;
            case "entered":
                instructions.Add(Instruction(10, CilOperation.Branch, new CilOperand.BranchTarget(3)));
                break;
            case "other parameter":
                instructions[3] = Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(0));
                break;
            case "other type":
                instructions[4] = Instruction(4, CilOperation.LoadObject, new CilOperand.TypeIdentity(Int));
                break;
            case "address from a local":
                instructions[0] = Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0));
                break;
        }
        var body = Body([.. instructions]);

        Assert.Same(body, Forwarder().Rewrite(body));
    }

    // ldarg.1; value; stobj T; ldarg.1; ldobj T; brfalse; ...; ret
    private static CilMethodBody Stores(CliTypeIdentity type, CilInstruction value) => Body(
        Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
        value,
        Instruction(2, CilOperation.StoreObject, new CilOperand.TypeIdentity(type)),
        Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(1)),
        Instruction(4, CilOperation.LoadObject, new CilOperand.TypeIdentity(type)),
        Instruction(5, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
        Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        Instruction(7, CilOperation.Return),
        Instruction(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        Instruction(9, CilOperation.Return));

    private static CilMethodBody Rewrite(CilMethodBody body)
    {
        var rewritten = Forwarder().Rewrite(body);
        Assert.NotSame(body, rewritten);
        return rewritten;
    }

    private static StoredParameterLoadForwarder Forwarder() =>
        new(new StackEffectResolver(OperandCalledMethodResolver.Instance), new NonFallthroughEntryFinder());
}
