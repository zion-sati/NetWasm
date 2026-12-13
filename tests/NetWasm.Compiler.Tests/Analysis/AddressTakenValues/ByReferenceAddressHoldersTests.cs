// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// The by-reference locals whose every load reads the address their one store wrote, over in-memory bodies: one stored
// before and dominating each of its loads, as an inlined call's spill of its receiver is, holds that address; one
// stored twice, addressed or pinned, or loaded before its store, where the store need not have run, in a handler of
// the store's try or where nothing reaches, does not. StructLocalScalarReplacerTests holds what the struct replacer
// does with one.
public sealed class ByReferenceAddressHoldersTests
{
    private const int Value = 0;
    private const int Holder = 1;
    private const int Number = 2;
    private const int Other = 3;

    private static readonly AssemblyIdentity Assembly = new("ByReferenceAddressHoldersUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    // ref int r = ref value; r = 5; ref int o = ref value; if (flag) { r = 1; read o } return r: both hold value's
    // address, read in the store's block and in blocks it dominates; the int local stored once is no by-reference local.
    [Fact]
    public void ALocalStoredOnceBeforeItsLoadsHoldsItsAddress()
    {
        var body = Body(code => code
            .Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Holder)
            .Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadInt32, 5).Op(CilOperation.StoreObject, Type(Int32))
            .Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Other)
            .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "read")
            .Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreObject, Type(Int32))
            .Local(CilOperation.LoadLocal, Other).Op(CilOperation.LoadObject, Type(Int32)).Op(CilOperation.Pop)
            .Label("read").Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadObject, Type(Int32))
            .Local(CilOperation.StoreLocal, Number).Local(CilOperation.LoadLocal, Number).Return());

        var holders = Find(body);

        Assert.Equal(2, holders.Count);
        Assert.Equal(1, holders[Holder]);
        Assert.Equal(6, holders[Other]);
    }

    public static TheoryData<string> Unproven() =>
    [
        "stored twice", "addressed", "pinned", "read before its store", "read where the store need not have run",
        "read in a handler of the store's try", "read where nothing reaches",
    ];

    [Theory]
    [MemberData(nameof(Unproven))]
    public void ALocalItCannotProveHoldsNothing(string shape)
    {
        ImmutableHashSet<int> pinned = [];
        ImmutableArray<CilExceptionRegion> regions = [];
        Func<CilBuilder, CilBuilder> code = shape switch
        {
            "stored twice" => code => code
                .Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Holder)
                .Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Holder)
                .Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadObject, Type(Int32)).Return(),
            "addressed" => code => code
                .Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Holder)
                .Local(CilOperation.LoadLocalAddress, Holder).Op(CilOperation.Pop)
                .Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadObject, Type(Int32)).Return(),
            "read before its store" => code => code
                .Branch(CilOperation.Branch, "store")
                .Label("read").Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadObject, Type(Int32)).Return()
                .Label("store").Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Holder)
                .Branch(CilOperation.Branch, "read"),
            "read where the store need not have run" => code => code
                .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "read")
                .Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Holder)
                .Label("read").Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadObject, Type(Int32)).Return(),
            "read in a handler of the store's try" => code => code
                .Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Holder) // 0, 1: the try
                .Branch(CilOperation.Leave, "end") // 2
                .Op(CilOperation.Pop).Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadObject, Type(Int32)) // 3-5: the catch
                .Op(CilOperation.Pop).Branch(CilOperation.Leave, "end") // 6, 7
                .Label("end").Op(CilOperation.LoadInt32, 0).Return(),
            "read where nothing reaches" => code => code
                .Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Holder)
                .Op(CilOperation.LoadInt32, 0).Return()
                .Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadObject, Type(Int32)).Return(),
            // Pinned.
            _ => code => code
                .Local(CilOperation.LoadLocalAddress, Value).Local(CilOperation.StoreLocal, Holder)
                .Local(CilOperation.LoadLocal, Holder).Op(CilOperation.LoadObject, Type(Int32)).Return(),
        };
        if (shape == "pinned") pinned = [Holder];
        if (shape == "read in a handler of the store's try")
        {
            regions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 3, 3, 5, new EntityKey(Assembly, 0x02000002), null)];
        }
        var body = Body(code) with { PinnedLocals = pinned, ExceptionRegions = regions };

        Assert.Empty(Find(body));
    }

    [Fact]
    public void ABodyAndAGraphAreRequired()
    {
        var holders = new ByReferenceAddressHolders(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()));
        var body = Body(code => code.Op(CilOperation.LoadInt32, 0).Return());

        Assert.Throws<ArgumentNullException>(() => holders.Find(null!, Graph(body)));
        Assert.Throws<ArgumentNullException>(() => holders.Find(body, null!));
    }

    private static IReadOnlyDictionary<int, int> Find(CilMethodBody body) =>
        new ByReferenceAddressHolders(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())).Find(body, Graph(body));

    private static ControlFlowGraph Graph(CilMethodBody body) => new ControlFlowGraphBuilderFactory().Create().Build(body);

    private static CilOperand.TypeIdentity Type(CliTypeIdentity type) => new(type);

    // static int Run(bool flag), with an int, two by-reference locals to ints and another int.
    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true,
            MethodSignatureModel.Create(Int32, Int32), 0);
        CliTypeIdentity[] locals = [Int32, CliTypeIdentity.ManagedByReference(Int32), Int32, CliTypeIdentity.ManagedByReference(Int32)];
        return new(method, 8, [.. locals.Select(local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }
}
