// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand);

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// The reference fields a body loads that could hold no null, before the constructors and stores are read: one row a
// reason a loaded field is no candidate, and the ones that are.
public sealed class NeverNullFieldCandidateFinderTests
{
    private static readonly EntityKey Holder = new(Assembly, 0x02000001);
    private static readonly EntityKey Built = new(Assembly, 0x02000002);
    private static readonly EntityKey Base = new(Assembly, 0x02000003);
    private static readonly EntityKey Root = new(Assembly, 0x02000004);
    private static readonly EntityKey Unconstructed = new(Assembly, 0x02000005);
    private static readonly EntityKey Finalized = new(Assembly, 0x02000006);
    private static readonly EntityKey Extra = new(Assembly, 0x02000007);
    private static readonly CliTypeIdentity UnconstructedType = CliTypeIdentity.Named(Assembly, "Fixture", "Unconstructed", false);
    private static readonly CliTypeIdentity FinalizedType = CliTypeIdentity.Named(Assembly, "Fixture", "Finalized", false);
    private static readonly FieldDefinitionModel Kept = Field(0x21, Holder);
    private static readonly FieldDefinitionModel Number = new(new(Assembly, 0x04000022), Holder, "number", CliValueKind.I4, false);
    private static readonly FieldDefinitionModel Literal = Field(0x23, Holder, isStatic: true) with { IsLiteral = true };
    private static readonly FieldDefinitionModel Addressed = Field(0x24, Holder);
    private static readonly FieldDefinitionModel PoppedAddress = Field(0x25, Holder);
    private static readonly FieldDefinitionModel Reflected = Field(0x26, Holder);
    private static readonly FieldDefinitionModel NoDefault = Field(0x27, Holder);
    private static readonly FieldDefinitionModel OfBuilt = Field(0x28, Built);
    private static readonly FieldDefinitionModel OfBase = Field(0x29, Base);
    private static readonly FieldDefinitionModel OfFinalized = Field(0x2a, Finalized);
    private static readonly FieldDefinitionModel Static = Field(0x2b, Holder, isStatic: true);
    private static readonly FieldDefinitionModel RuntimeWritten = Field(0x2c, Holder, isStatic: true);
    private static readonly FieldDefinitionModel StaticAddressed = Field(0x2d, Holder, isStatic: true);
    private static readonly FieldDefinitionModel StaticPoppedAddress = Field(0x2e, Holder, isStatic: true);
    private static readonly FieldDefinitionModel StoredOnly = Field(0x2f, Holder);
    private static readonly FieldDefinitionModel[] All =
    [
        Kept, Number, Literal, Addressed, PoppedAddress, Reflected, NoDefault, OfBuilt, OfBase, OfFinalized, Static,
        RuntimeWritten, StaticAddressed, StaticPoppedAddress, StoredOnly,
    ];

    [Fact]
    public void ALoadedReferenceFieldOnlyILSetsIsACandidate()
    {
        Assert.Equal([Kept.Key], Find([.. Load(Kept)]).Keys);
        Assert.Equal([Static.Key], Find([.. Load(Static)]).Keys);
    }

    [Fact]
    public void AFieldNoBodyLoadsIsNone() => Assert.Empty(Find([Arg(0), Null(), Store(StoredOnly)]));

    [Fact]
    public void AValueOrALiteralIsNone() => Assert.Empty(Find([.. Load(Number), .. Load(Literal)]));

    // An address may be written through; one popped at once, the class-initialization check, is not.
    [Fact]
    public void AnAddressTakenIsNoneUnlessPoppedAtOnce()
    {
        Assert.Empty(Find([.. Load(Addressed), .. Address(Addressed, popped: false)]));
        Assert.Empty(Find([.. Load(StaticAddressed), .. Address(StaticAddressed, popped: false)]));
        Assert.Equal([PoppedAddress.Key, StaticPoppedAddress.Key],
            Find([.. Load(PoppedAddress), .. Address(PoppedAddress, popped: true), .. Load(StaticPoppedAddress),
                .. Address(StaticPoppedAddress, popped: true)]).Keys);
    }

    [Fact]
    public void AFieldReflectionCanSetIsNone() =>
        Assert.Empty(Find([.. Load(Reflected)], reflected: [Reflected]));

    [Fact]
    public void AStaticTheRuntimeWritesIsNone() => Assert.Empty(Find([.. Load(RuntimeWritten)]));

    [Fact]
    public void AnInstanceFieldWithoutADefaultOnlyILSetsIsNone() => Assert.Empty(Find([.. Load(NoDefault)]));

    [Fact]
    public void AFieldOfATypeBuiltWithoutILIsNone() => Assert.Empty(Find([.. Load(OfBuilt)]));

    // An object made without its constructor, or finalized after its constructor threw, holds its base types' fields
    // unset too. The second chain stops at the root the first gave.
    [Fact]
    public void AFieldOfAnUnconstructedOrFinalizedTypesChainIsNone()
    {
        var chains = new Chains();
        Assert.Empty(Find([.. Load(OfBase), .. Load(OfFinalized)], unconstructed: true, finalized: true, chains: chains));
        Assert.Equal(3 + 2, chains.Pulled);
        Assert.Equal([OfBase.Key, OfFinalized.Key], Find([.. Load(OfBase), .. Load(OfFinalized)]).Keys);
        Assert.Equal([OfFinalized.Key], Find([.. Load(OfBase), .. Load(OfFinalized)], unconstructed: true).Keys);
        Assert.Equal([OfBase.Key], Find([.. Load(OfBase), .. Load(OfFinalized)], finalized: true).Keys);
    }

    // The candidates come in the order the bodies first load them.
    [Fact]
    public void CandidatesComeInTheOrderOfTheirFirstLoad() =>
        Assert.Equal([Static.Key, Kept.Key], Find([.. Load(Static), .. Load(Kept), .. Load(Static)]).Keys);

    [Fact]
    public void AMissingArgumentFails()
    {
        var finder = Finder(new Chains());
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Program([], [], false, false), null!));
    }

    private static FieldDefinitionModel Field(int token, EntityKey type, bool isStatic = false) =>
        new(new(Assembly, 0x04000000 + token), type, $"f{token:x}", CliValueKind.ManagedReference, isStatic);

    private static CilOperand.FieldInstance Operand(FieldDefinitionModel field) =>
        new(new(field, Owner, field.FieldType == CliValueKind.I4 ? Int32 : Object));

    private static Code[] Load(FieldDefinitionModel field) =>
        field.IsStatic ? [(CilOperation.LoadStaticField, Operand(field)), Pop()] : [Arg(0), (CilOperation.LoadField, Operand(field)), Pop()];

    private static Code Store(FieldDefinitionModel field) => (CilOperation.StoreField, Operand(field));

    private static Code[] Address(FieldDefinitionModel field, bool popped)
    {
        Code take = field.IsStatic ? (CilOperation.LoadStaticFieldAddress, Operand(field)) : (CilOperation.LoadFieldAddress, Operand(field));
        Code[] head = field.IsStatic ? [take] : [Arg(0), take];
        return popped ? [.. head, Pop()] : [.. head, Dup(), Pop(), Pop()];
    }

    private static IReadOnlyDictionary<EntityKey, FieldDefinitionModel> Find(Code[] code,
        FieldDefinitionModel[]? reflected = null, bool unconstructed = false, bool finalized = false, Chains? chains = null)
    {
        var program = Program([.. code, Ret()], reflected ?? [], unconstructed, finalized);
        return Finder(chains ?? new Chains()).Find(program, [.. program.Methods.Values]);
    }

    private static ReachableProgram Program(Code[] code, FieldDefinitionModel[] reflected, bool unconstructed, bool finalized)
    {
        var method = Method(1, returns: Void, parameters: [Object]);
        var finalizer = Method(2, returns: Void, isStatic: false, name: "Finalize");
        var bodies = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty;
        if (code.Length > 0) bodies = bodies.Add(method.Definition.Key, Body(method, code));
        return new ReachableProgram(null, bodies.ToProgramDictionary(), [], [], [], [], [], [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
            finalized ? ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty.Add(FinalizedType, finalizer)
                : ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
        {
            UninitializedObjectTypes = unconstructed ? [UnconstructedType] : [],
            FieldDescriptors = reflected.ToImmutableDictionary(static field => field.Name, static field => new FieldInstanceModel(field, Owner, Object)),
        };
    }

    private static NeverNullFieldCandidateFinder Finder(Chains chains) =>
        new(new Fields(), new Defaults(), new RuntimeFields(), new BuiltWithoutIL(), chains);

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => All.Single(field => field.Key == key);
    }

    private sealed class Defaults : IInstanceFieldDefaults
    {
        public CilInstruction? Default(FieldDefinitionModel field) =>
            field == NoDefault ? null : new(0, 1, CilOperation.LoadNull, new CilOperand.None());
    }

    private sealed class RuntimeFields : IRuntimeWrittenFields
    {
        public bool IsWritten(FieldDefinitionModel field) => field == RuntimeWritten;
    }

    private sealed class BuiltWithoutIL : IBuiltWithoutILBaseTypes
    {
        public bool Contains(EntityKey type) => type == Built;
    }

    // The unconstructed type's chain is itself, Base and Root; the finalized type's is itself, Root and one more.
    private sealed class Chains : IBaseTypeChainReader
    {
        public int Pulled { get; private set; }

        public IEnumerable<EntityKey> Read(CliTypeIdentity type)
        {
            foreach (var key in type == UnconstructedType ? new[] { Unconstructed, Base, Root } : [Finalized, Root, Extra])
            {
                Pulled++;
                yield return key;
            }
        }
    }
}
