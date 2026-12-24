// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// The prover records the stores the exact array store analysis finds on a body and the entry stacks its validation
// found, typing `this` as no array and each parameter by the instance's signature when there is one; it records nothing
// when disabled or when no store is exact.
public sealed class ArrayStoreProverTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Strings = CliTypeIdentity.SzArray(
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));
    private static readonly CliTypeIdentity Objects = CliTypeIdentity.SzArray(
        CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false));
    private static readonly IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> EntryStacks =
        new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [0] = [],
            [1] = [CliValueKind.ManagedReference],
            [2] = [CliValueKind.ManagedReference, CliValueKind.I4],
            [3] = [CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.ManagedReference],
            [4] = [],
        };

    [Fact]
    public void RecordsTheExactStoresOfAStaticMethod()
    {
        var stores = new Stores([3]);
        var body = Body(isStatic: true);

        var proved = new ArrayStoreProver(stores, true).Prove(body, EntryStacks);

        Assert.Equal(body.Instructions, proved.ArrayStoreProof!.Instructions);
        Assert.Equal([3], proved.ArrayStoreProof.ExactStores);
        Assert.True(proved.ArrayStoreProof.ProvesExact(proved.Instructions, proved.Instructions[3]));
        Assert.Equal(body.Instructions, stores.Instructions);
        Assert.Same(EntryStacks, stores.EntryStacks);
        Assert.Equal(Objects, stores.Argument!(0));
    }

    [Fact]
    public void TypesThisAsNoArrayAndParametersByTheInstance()
    {
        var stores = new Stores([3]);
        var body = Body(isStatic: false) with
        {
            MethodInstance = new MethodInstanceModel(Definition(isStatic: false), CliTypeIdentity.Named(Assembly, "Fixture", "Holder", false),
                [], new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Strings])),
        };

        new ArrayStoreProver(stores, true).Prove(body, EntryStacks);

        Assert.NotEqual(CliTypeShape.SzArray, stores.Argument!(0).Shape);
        Assert.Equal(Strings, stores.Argument(1));
    }

    [Fact]
    public void RecordsNothingWhenNoStoreIsExactOrWhenDisabled()
    {
        var stores = new Stores([3]);
        var body = Body(isStatic: true);

        Assert.Same(body, new ArrayStoreProver(new Stores([]), true).Prove(body, EntryStacks));
        Assert.Same(body, new ArrayStoreProver(stores, false).Prove(body, EntryStacks));
        Assert.Null(stores.Instructions);
    }

    // Only the levels whose emission leaves out exact stores' checks record them: O0 keeps every check.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void ProvesUnderTheSettingsThatLeaveOutExactStoresChecks(FinalWasmOptimization optimization, bool proves)
    {
        var body = Body(isStatic: true) with
        {
            Method = Definition(isStatic: true) with
            {
                Signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Strings]),
            },
        };

        var proved = ArrayStoreProverFactory.Create(new Types(), new Fields(), new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()).Resolve(optimization))
            .Prove(body, EntryStacks);

        Assert.Equal(proves, proved.ArrayStoreProof?.ExactStores.Contains(3) == true);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => ArrayStoreProverFactory.Create(new Types(), new Fields(), null!));
        Assert.Throws<ArgumentNullException>(() => new ArrayStoreProver(null!, true));
        var prover = new ArrayStoreProver(new Stores([]), true);
        Assert.Throws<ArgumentNullException>(() => prover.Prove(null!, EntryStacks));
        Assert.Throws<ArgumentNullException>(() => prover.Prove(Body(isStatic: true), null!));
    }

    private static MethodDefinitionModel Definition(bool isStatic) =>
        new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Store", isStatic,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Objects]), isStatic ? 1 : 2);

    // Stores null into element 0 of the array the last argument holds.
    private static CilMethodBody Body(bool isStatic) => new(Definition(isStatic), 3, [],
    [
        new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(isStatic ? 0 : 1)),
        new(1, 2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        new(2, 3, CilOperation.LoadNull, new CilOperand.None()),
        new(3, 4, CilOperation.StoreArrayElementReference, new CilOperand.None()),
        new(4, 5, CilOperation.Return, new CilOperand.None()),
    ]);

    // Records what the prover asks and answers with the given stores.
    private sealed class Stores(ImmutableHashSet<int> exact) : IExactArrayStoreAnalysis
    {
        public ImmutableArray<CilInstruction>? Instructions { get; private set; }
        public IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>? EntryStacks { get; private set; }
        public Func<int, CliTypeIdentity>? Argument { get; private set; }

        public ImmutableHashSet<int> ExactStores(
            ImmutableArray<CilInstruction> instructions,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
            ImmutableArray<CliTypeIdentity> localSignatureTypes,
            Func<int, CliTypeIdentity> argumentType)
        {
            (Instructions, EntryStacks, Argument) = (instructions, instructionEntryStacks, argumentType);
            return exact;
        }
    }

    // string needs no definition to be exact.
    private sealed class Types : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => throw new NotSupportedException();
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();
    }
}
