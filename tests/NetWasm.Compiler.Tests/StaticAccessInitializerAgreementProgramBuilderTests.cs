// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// Every type initializer the built program keeps and does not preinitialize is one the optimizer took to run at its
// type's static accesses; any other fails the build before the program is used.
public sealed class StaticAccessInitializerAgreementProgramBuilderTests
{
    private static readonly AssemblyIdentity Assembly = new("initializer-agreement");
    private static readonly EntityKey Kept = new(Assembly, 0x06000001);
    private static readonly EntityKey Preinitialized = new(Assembly, 0x06000002);

    // The preinitialized initializer's type is quiet and is not asked about.
    [Fact]
    public void AProgramWhoseKeptInitializersAllRunIsReturned()
    {
        var inner = new InnerBuilder(Program([Kept, Preinitialized], preinitialized: Preinitialized));
        var classifier = new Classifier(runs: true);

        var program = Builder(inner, classifier).Build(null, [], ReachabilityLedgerSnapshot.From(new ReachabilityLedger()),
            null!, null!);

        Assert.Same(inner.Result, program);
        Assert.Equal([TypeOf(Kept)], classifier.Asked);
    }

    [Fact]
    public void AKeptInitializerTheOptimizerTookToRunNowhereFailsTheBuild()
    {
        var inner = new InnerBuilder(Program([Kept], preinitialized: null));

        var error = Assert.Throws<CompilerException>(() => Builder(inner, new Classifier(runs: false)).Build(null, [],
            ReachabilityLedgerSnapshot.From(new ReachabilityLedger()), null!, null!));

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
        Assert.Contains(Kept.ToString(), error.Diagnostic.Message, StringComparison.Ordinal);
    }

    // Through the capability interface the composition root uses.
    private static IReachableProgramBuilder Builder(InnerBuilder inner, Classifier classifier)
    {
        IReachableProgramBuilder builder = new StaticAccessInitializerAgreementProgramBuilder(inner, new Methods(), classifier);
        return builder;
    }

    private static EntityKey TypeOf(EntityKey method) => new(Assembly, 0x02000000 | method.MetadataToken & 0xff);

    private static ReachableProgram Program(EntityKey[] initializers, EntityKey? preinitialized) => new(
        null, ProgramCollections.EmptyDictionary<EntityKey, ManagedMethodBody>(), [], [], [.. initializers], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
    {
        PreinitializedTypes = preinitialized is { } key
            ? ImmutableDictionary<EntityKey, PreinitializedType>.Empty.Add(key, new PreinitializedType(TypeOf(key), []))
            : ImmutableDictionary<EntityKey, PreinitializedType>.Empty,
    };

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, TypeOf(key), ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
    }

    private sealed class Classifier(bool runs) : IStaticAccessInitializerClassifier
    {
        public List<EntityKey> Asked { get; } = [];

        public bool MayRunInitializer(EntityKey type)
        {
            Asked.Add(type);
            return runs;
        }
    }

    private sealed class InnerBuilder(ReachableProgram result) : IReachableProgramBuilder
    {
        public ReachableProgram Result { get; } = result;

        public ReachableProgram Build(
            MethodDefinitionModel? entryPoint,
            ImmutableArray<ProgramExport> exports,
            ReachabilityLedgerSnapshot state,
            IDelegateTypeRecognizer delegateTypes,
            ITypeTestPlanner typeTestPlanner) => Result;
    }
}
