// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ValueTypeFieldBodies;

public sealed class Int32LocalInitializerRewriterTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("int32", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("int64", CliValueKind.I8);

    private static CilInstruction Initialize(int offset, CliTypeIdentity type) =>
        new(offset, offset + 1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(type));

    private static CilMethodBody Rewrite(CilMethodBody body) =>
        new Int32LocalInitializerRewriter(new NonFallthroughEntryFinder()).Rewrite(body);

    [Fact]
    public void AnIntLocalIsStoredAsZero()
    {
        var rewritten = Rewrite(Body(Method(isStatic: true), [Int32, Int32], Load(0, CilOperation.LoadLocalAddress, 1), Initialize(1, Int32)));

        Assert.Equal([CilOperation.LoadInt32, CilOperation.StoreLocal], rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(0), rewritten.Instructions[0].Operand);
        Assert.Equal(new CilOperand.Index(1), rewritten.Instructions[1].Operand);
    }

    // `(first ? ref a : ref b) = default(T)`: the other path brings b's address.
    [Fact]
    public void AnInitializationAnotherPathReachesStays()
    {
        var body = Body(Method(isStatic: true), [Int32, Int32], Load(0, CilOperation.LoadLocalAddress, 1),
            new CilInstruction(1, 2, CilOperation.Branch, new CilOperand.BranchTarget(3)), Load(2, CilOperation.LoadLocalAddress, 0), Initialize(3, Int32));

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void OtherTypesAndAddressesStay()
    {
        var body = Body(Method(isStatic: true), [Int64], Load(0, CilOperation.LoadLocalAddress, 0), Initialize(1, Int64),
            Load(2, CilOperation.LoadLocalAddress, 0), new CilInstruction(3, 4, CilOperation.Pop, new CilOperand.None()),
            Load(4, CilOperation.LoadArgument, 0), Initialize(5, Int32));

        Assert.Same(body, Rewrite(body));
        Assert.Throws<ArgumentNullException>(() => new Int32LocalInitializerRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
