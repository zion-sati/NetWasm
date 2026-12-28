// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

public sealed class HeldValueRunnerTests
{
    private static readonly LocalMethod Method = new(new IntegerCode().Body(), new HashSet<int>(), new HashSet<int>());
    private static readonly ImmutableArray<CilInstruction> Code = [new(30, 31, CilOperation.StoreLocal, new CilOperand.Index(0)), new(40, 41, CilOperation.StoreLocal, new CilOperand.Index(0))];
    private static readonly HeldValue[] Held = [new(7, 3), new(9, 0)];

    private static HeldValue Run(StoredLocalValue? stored, int index = 0) =>
        new HeldValueRunner(new FixedStore(stored)).Run(Method, Code, index, Held);

    [Fact]
    public void ALocalPlusANumberIsOfThatLocalsClass()
    {
        Assert.Equal(new(7, 7), Run(new(0, 4, 0)));
        Assert.Equal(new(7, unchecked(int.MaxValue + 3)), Run(new(0, int.MaxValue, 0)));
    }

    [Fact]
    public void ANumberIsAConstant() => Assert.Equal(new(HeldValue.Constant, 4), Run(new(null, 4, 0)));

    [Fact]
    public void AnythingElseIsAClassOfItsOwnAtEachPlace()
    {
        Assert.Equal(new(32, 0), Run(null));
        Assert.Equal(new(42, 0), Run(null, 1));
    }

    [Fact]
    public void RejectsMissingInput() =>
        Assert.Throws<ArgumentNullException>("held", () => new HeldValueRunner(new FixedStore(null)).Run(Method, [], 0, null!));

    private sealed class FixedStore(StoredLocalValue? stored) : IStoredLocalValueReader
    {
        public StoredLocalValue? Read(LocalMethod method, ImmutableArray<CilInstruction> code, int index) => stored;
    }
}
