// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.FieldValues;

public sealed class AlwaysSetFieldFinderTests
{
    // A field its constructors store before a load can find it does not start as zero, unless an object of its type can be
    // without a constructor's run, or its address is taken.
    [Fact]
    public void AFieldStartsAsZeroUnlessEveryConstructorStoresItFirst()
    {
        var program = ValidationTestData.Program();
        var loads = Body(Main, [], Op(CilOperation.LoadNull), With(CilOperation.LoadField, KindField), Op(CilOperation.Pop), Op(CilOperation.Return));
        var addresses = Body(Take, [], Op(CilOperation.LoadNull), With(CilOperation.LoadFieldAddress, KindField), Op(CilOperation.Pop),
            Number(0), Op(CilOperation.Return));
        Assert.False(StartsUnset(new Facts(), program, loads));
        Assert.True(StartsUnset(new Facts { Initialized = false }, program, loads));
        Assert.True(StartsUnset(new Facts(), program));
        Assert.True(StartsUnset(new Facts(), program, loads, addresses));
        Assert.True(StartsUnset(new Facts { Default = null }, program, loads));
        Assert.True(StartsUnset(new Facts(), program with { UninitializedObjectTypes = [Node, Leaf] }, loads));
        Assert.True(StartsUnset(new Facts(), program with { Finalizers = ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty.Add(Node, Main) }, loads));

        static bool StartsUnset(Facts facts, ReachableProgram program, params ManagedMethodBody[] bodies) =>
            !new AlwaysSetFieldFinder(facts, facts, new UnconstructedTypeFinder(facts), facts).Find(program, bodies).Contains(KindField.Definition.Key);
    }

    private sealed class Facts : IFieldRepository, IInstanceFieldDefaults, IBaseTypeChainReader, IInitializedFieldFinder
    {
        public CilInstruction? Default { get; init; } = Number(0);

        public bool Initialized { get; init; } = true;

        public FieldDefinitionModel GetField(EntityKey key) => KindField.Definition;

        CilInstruction? IInstanceFieldDefaults.Default(FieldDefinitionModel field) => Default;

        // Every type's base is the one that declares the field.
        public IEnumerable<EntityKey> Read(CliTypeIdentity type) => [KindField.Definition.DeclaringType];

        public IReadOnlyDictionary<EntityKey, FieldDefinitionModel> Find(IReadOnlyList<ManagedMethodBody> bodies,
            IReadOnlyDictionary<EntityKey, FieldDefinitionModel> candidates) =>
            Initialized ? candidates : ImmutableDictionary<EntityKey, FieldDefinitionModel>.Empty;
    }
}
