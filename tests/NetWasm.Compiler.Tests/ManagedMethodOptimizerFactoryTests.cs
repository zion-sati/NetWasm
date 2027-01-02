// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Tests;

public sealed class ManagedMethodOptimizerFactoryTests
{
    // With the loop-invariant slot versioner's proofs off, and with both on and its originals placed in method twins.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FactoryCreatesTheSelectedManagedOptimizer(bool versionedLoops)
    {
        var dependencies = new Dependencies();
        var settings = new WasmOptimizationSettings(
            NetWasm.Compiler.ComponentModel.FinalWasmOptimization.O3,
            ManagedOptimizationMode.Speed,
            WasmInlineAnnotationSelection.Preserve,
            WasmInlineAnnotationSelection.Preserve,
            LoopInvariantFieldHoistingPolicy.Conservative,
            StaticDataViewEliminationPolicy.Conservative);
        if (versionedLoops)
        {
            settings = settings with
            {
                NewObjectNullCheckElimination = NewObjectNullCheckEliminationPolicy.ConstructedObjects,
                ByRefNullCheckElimination = ByRefNullCheckEliminationPolicy.VersionedLoops,
                LoopVersionPlacement = LoopVersionPlacementPolicy.MethodTwin,
            };
        }

        var optimizer = Factory().Create(
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            dependencies,
            settings,
            4,
            throws: versionedLoops);

        Assert.IsType<ManagedMethodOptimizationPipeline>(optimizer);
    }

    [Fact]
    public void FactoryRejectsEveryMissingDependency()
    {
        var dependencies = new Dependencies();
        var settings = new WasmOptimizationSettings(
            NetWasm.Compiler.ComponentModel.FinalWasmOptimization.O3,
            ManagedOptimizationMode.Speed,
            WasmInlineAnnotationSelection.Preserve,
            WasmInlineAnnotationSelection.Preserve);
        var factory = Factory();

        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizerFactory(
                null!,
                new ControlFlowGraphBuilderFactory(),
                new ArrayBoundsCheckEliminatorFactory(), new RepeatedArrayAccessEliminatorFactory(),
                new ObjectNullCheckEliminatorFactory(), new ByRefNullCheckEliminatorFactory(), new IntegerCheckEliminatorFactory(), new NonThrowingInstructionClassifier()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizerFactory(
                new TypedStackValidatorFactory(
                    new StackTypeCompatibilityValidator()),
                null!,
                new ArrayBoundsCheckEliminatorFactory(), new RepeatedArrayAccessEliminatorFactory(),
                new ObjectNullCheckEliminatorFactory(), new ByRefNullCheckEliminatorFactory(), new IntegerCheckEliminatorFactory(), new NonThrowingInstructionClassifier()));
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator());
        var graphs = new ControlFlowGraphBuilderFactory();
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodOptimizerFactory(stacks, graphs, null!,
            new RepeatedArrayAccessEliminatorFactory(), new ObjectNullCheckEliminatorFactory(), new ByRefNullCheckEliminatorFactory(), new IntegerCheckEliminatorFactory(), new NonThrowingInstructionClassifier()));
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodOptimizerFactory(stacks, graphs, new ArrayBoundsCheckEliminatorFactory(),
            null!, new ObjectNullCheckEliminatorFactory(), new ByRefNullCheckEliminatorFactory(), new IntegerCheckEliminatorFactory(), new NonThrowingInstructionClassifier()));
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodOptimizerFactory(stacks, graphs, new ArrayBoundsCheckEliminatorFactory(),
            new RepeatedArrayAccessEliminatorFactory(), null!, new ByRefNullCheckEliminatorFactory(), new IntegerCheckEliminatorFactory(), new NonThrowingInstructionClassifier()));
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodOptimizerFactory(stacks, graphs, new ArrayBoundsCheckEliminatorFactory(),
            new RepeatedArrayAccessEliminatorFactory(), new ObjectNullCheckEliminatorFactory(), new ByRefNullCheckEliminatorFactory(), null!, new NonThrowingInstructionClassifier()));
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodOptimizerFactory(stacks, graphs, new ArrayBoundsCheckEliminatorFactory(),
            new RepeatedArrayAccessEliminatorFactory(), new ObjectNullCheckEliminatorFactory(), null!, new IntegerCheckEliminatorFactory(), new NonThrowingInstructionClassifier()));
        Assert.Throws<ArgumentNullException>("handledCode", () => new ManagedMethodOptimizerFactory(stacks, graphs, new ArrayBoundsCheckEliminatorFactory(),
            new RepeatedArrayAccessEliminatorFactory(), new ObjectNullCheckEliminatorFactory(), new ByRefNullCheckEliminatorFactory(),
            new IntegerCheckEliminatorFactory(), null!));

        Assert.Throws<ArgumentNullException>(() => factory.Create(
            null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, dependencies, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, settings, 4));
        Assert.Throws<ArgumentNullException>(() => factory.Create(
            dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, dependencies, null!, 4));
    }

    private static ManagedMethodOptimizerFactory Factory() => new(
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()),
        new ControlFlowGraphBuilderFactory(),
        new ArrayBoundsCheckEliminatorFactory(), new RepeatedArrayAccessEliminatorFactory(),
        new ObjectNullCheckEliminatorFactory(), new ByRefNullCheckEliminatorFactory(), new IntegerCheckEliminatorFactory(), new NonThrowingInstructionClassifier());

    private sealed class Dependencies :
        IStaticAccessInitializerClassifier,
        IDelegateMethodClassifier,
        NetWasm.Compiler.Analysis.Fusion.IObjectCreationMethodResolver,
        NetWasm.Compiler.Analysis.ReturnedArguments.IReturnedValueMembersResolver,
        NetWasm.Compiler.Metadata.IMethodBodyReader,
        NetWasm.Compiler.Core.ITypeRepository,
        NetWasm.Compiler.Core.IFieldRepository,
        NetWasm.Compiler.Core.IMethodRepository,
        IMethodSpecializer,
        ICalledMethodResolver,
        NetWasm.Compiler.Core.IRuntimeIntrinsicRegistry,
        NetWasm.Compiler.Analysis.Constants.IRunningBodyClassifier,
        IDispatchTargetResolver,
        IFinalizerResolver,
        NetWasm.Compiler.Core.ITypeDefinitionResolver,
        NetWasm.Compiler.Analysis.Loops.IArrayLoopMethodResolver,
        NetWasm.Compiler.Analysis.Loops.ISpanLengthResolver,
        NetWasm.Compiler.Analysis.Loops.IVectorLoopMethodResolver
    {
        NetWasm.Compiler.Analysis.ReturnedArguments.ReturnedValueMembers NetWasm.Compiler.Analysis.ReturnedArguments.IReturnedValueMembersResolver.Resolve(
            System.Collections.Immutable.ImmutableArray<NetWasm.Compiler.Core.CliTypeIdentity> values) => throw new NotSupportedException();

        NetWasm.Compiler.Core.MethodInstanceModel NetWasm.Compiler.Analysis.Fusion.IObjectCreationMethodResolver.Resolve(NetWasm.Compiler.Core.CliTypeIdentity type) =>
            throw new NotSupportedException();

        public NetWasm.Compiler.Core.MethodInstanceModel Resolve(
            NetWasm.Compiler.Analysis.Loops.VectorLoopMethod method, NetWasm.Compiler.Core.CliTypeIdentity lane) =>
            throw new InvalidOperationException();

        public NetWasm.Compiler.Core.MethodInstanceModel Resolve(string name, NetWasm.Compiler.Core.CliTypeIdentity element) =>
            throw new InvalidOperationException();

        public NetWasm.Compiler.Core.MethodInstanceModel Resolve(NetWasm.Compiler.Core.MethodInstanceModel indexer) =>
            throw new InvalidOperationException();

        public NetWasm.Compiler.Core.TypeDefinitionModel ResolveTypeIdentity(NetWasm.Compiler.Core.CliTypeIdentity identity) =>
            throw new NotSupportedException();

        public NetWasm.Compiler.Core.MethodInstanceModel? Resolve(NetWasm.Compiler.Core.CliTypeIdentity allocatedType) => null;

        public NetWasm.Compiler.Core.DispatchTargetModel? Resolve(
            NetWasm.Compiler.Core.MethodInstanceModel declaration,
            NetWasm.Compiler.Core.CliTypeIdentity receiver) => null;

        public NetWasm.Compiler.Core.CilMethodBody ReadMethodBody(
            NetWasm.Compiler.Core.MethodDefinitionModel method) =>
            throw new InvalidOperationException();

        public NetWasm.Compiler.Core.CilMethodBody ReadMethodBody(
            NetWasm.Compiler.Core.MethodInstanceModel method) =>
            throw new InvalidOperationException();

        public bool Runs(NetWasm.Compiler.Core.MethodDefinitionModel method) => true;

        public bool MayRunInitializer(NetWasm.Compiler.Core.EntityKey type) => true;

        public NetWasm.Compiler.Core.TypeDefinitionModel GetTypeDefinition(
            NetWasm.Compiler.Core.EntityKey key) =>
            throw new InvalidOperationException();

        public NetWasm.Compiler.Core.MethodDefinitionModel GetMethod(
            NetWasm.Compiler.Core.EntityKey key) =>
            throw new InvalidOperationException();

        public NetWasm.Compiler.Core.FieldDefinitionModel GetField(
            NetWasm.Compiler.Core.EntityKey key) =>
            throw new InvalidOperationException();

        public NetWasm.Compiler.Core.CilMethodBody Rewrite(
            NetWasm.Compiler.Core.CilMethodBody body) => body;

        public NetWasm.Compiler.Core.MethodInstanceModel? Resolve(
            NetWasm.Compiler.Core.CilInstruction instruction) => null;

        public DelegateMethodKind Classify(NetWasm.Compiler.Core.MethodInstanceModel method) => DelegateMethodKind.None;

        public bool TryGetIntrinsic(NetWasm.Compiler.Core.EntityKey method, out NetWasm.Compiler.Core.RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }
}
