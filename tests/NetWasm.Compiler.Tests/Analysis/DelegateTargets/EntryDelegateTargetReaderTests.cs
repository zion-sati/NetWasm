// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.DelegateTargets;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DelegateTargets;

using static DelegateTargetTestKit;

// The locals loaded with known delegates' targets ahead of all else in the method.
public sealed class EntryDelegateTargetReaderTests
{
    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ReadsTheLoadsTheMethodStartsWith(string shape)
    {
        var (body, expected) = Cases[shape];

        Assert.Equal(expected, string.Join(" ", new EntryDelegateTargetReader(Finder()).Read(body).Order()));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new EntryDelegateTargetReader(null!));
        Assert.Throws<ArgumentNullException>(() => new EntryDelegateTargetReader(Finder()).Read(null!));
    }

    private static CilMethodBody Both(Func<CilBuilder, CilBuilder> write) =>
        Body(write, new KnownArgument(0, Delegate()), new KnownArgument(1, Delegate()));

    private static readonly Dictionary<string, (CilMethodBody Body, string Expected)> Cases = new()
    {
        ["two loads and a nop first"] = (Both(static code => code.Op(CilOperation.Nop).Load(0, 1).Load(1, 2).Return()), "(False, 1) (False, 2)"),
        ["something between the loads"] = (Both(static code => code.Load(0, 1).Op(CilOperation.LoadNull).Op(CilOperation.Pop).Load(1, 2)
            .Return()), "(False, 1)"),
        ["constants stored ahead of the loads"] = (Both(static code => code
            .Op(CilOperation.LoadInt32, 2).Local(CilOperation.StoreLocal, 3).Load(0, 1)
            .Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 3).Load(1, 2).Return()), "(False, 1) (False, 2)"),
        ["slots copied ahead of the loads"] = (Both(static code => code
            .Local(CilOperation.LoadArgument, 1).Local(CilOperation.StoreLocal, 0).Load(0, 1)
            .Local(CilOperation.LoadLocal, 3).Local(CilOperation.StoreLocal, 3).Load(1, 2).Return()), "(False, 1) (False, 2)"),
        ["something ahead of the load"] = (Both(static code => code.Op(CilOperation.LoadNull).Op(CilOperation.Pop).Load(0, 1).Return()), ""),
        ["nothing loaded"] = (Both(static code => code.Return()), ""),
    };
}
