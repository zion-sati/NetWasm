// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Core.CilOperation;

namespace NetWasm.Compiler.Tests.Analysis;

// Each local's loads, stores and addresses, by instruction index in body order; a local the body never names, and an
// argument, have no entry.
public sealed class LocalUseReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("LocalUseReaderTests");

    [Fact]
    public void EachLocalsUsesAreReadByKind()
    {
        // 0 ldarg 0; 1 stloc 0; 2 ldloca 1; 3 ldloc 0; 4 stloc 1; 5 ldloc 0; 6 ldloca 0; 7 pop; 8 pop; 9 ret.
        var body = Body(code => code.Local(LoadArgument, 0).Local(StoreLocal, 0).Local(LoadLocalAddress, 1).Local(LoadLocal, 0)
            .Local(StoreLocal, 1).Local(LoadLocal, 0).Local(LoadLocalAddress, 0).Op(Pop).Op(Pop).Return());

        var uses = new LocalUseReader().Read(body);

        Assert.Equal([0, 1], uses.Keys.Order());
        Assert.Equal([3, 5], uses[0].Loads);
        Assert.Equal([1], uses[0].Stores);
        Assert.Equal([6], uses[0].Addresses);
        Assert.Empty(uses[1].Loads);
        Assert.Equal([4], uses[1].Stores);
        Assert.Equal([2], uses[1].Addresses);
    }

    [Fact]
    public void ABodyThatNamesNoLocalHasNoEntry() =>
        Assert.Empty(new LocalUseReader().Read(Body(code => code.Local(LoadArgument, 0).Return())));

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>("body", () => new LocalUseReader().Read(null!));

    // static int Run(int value) with three int locals.
    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write)
    {
        var int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true,
            MethodSignatureModel.Create(int32, int32), 1);
        return new(method, 8, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4], write(new CilBuilder()).Build());
    }
}
