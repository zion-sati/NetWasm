// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Validation;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

// The analysis of a compile: the program is reached, reported on and validated, then proven.
public sealed class CompilationAnalysisBuilderTests
{
    private static readonly ReachableProgram Reached = ValidationTestData.Program();
    private static readonly ReachableProgram NonNull = ValidationTestData.Program();
    private static readonly ReachableProgram Young = ValidationTestData.Program();

    private readonly StageCapabilities _capabilities = new();

    // Each check gets the reached program, and the reports come first: a compile that fails validation still leaves
    // them.
    [Fact]
    public void ReportsOnAndValidatesTheReachedProgramBeforeItIsProven()
    {
        var preparation = Preparation(options: EmissionFixtures.Options, javaScriptAsError: true);

        var analysis = Builder().Analyze(EmissionFixtures.Snapshot, preparation);

        Assert.Same(NonNull, analysis.Program);
        Assert.Equal(
            [
                typeof(IProgramReachabilityBuilder), typeof(ICompilerReceiverFlowReportWriter), typeof(ICompilerValueSetReportWriter),
                typeof(IReachabilityInvariantValidator), typeof(IPlainCoreModuleValidator), typeof(IComponentReachabilityValidator),
                typeof(IFieldAttributeDescriptorReaderFactory), typeof(IJsonEnumMemberNameValidator),
                typeof(IUnlinkedNativeImportReporter), typeof(IMissingMemberReporter), typeof(IJavaScriptHostRequirementReporter),
                typeof(IUnplannedAttributeQueryReporter), typeof(IGenericRecursionReporter),
                typeof(IUndefinedUnsafeAccessorReporter), typeof(IUntypedDelegateMarshallingReporter), typeof(IReceiverProverFactory), typeof(IReceiverProver),
            ],
            _capabilities.Calls.Select(call => call.Capability));
        Assert.Equal([EmissionFixtures.Snapshot, preparation, null], _capabilities.ArgumentsOf<IProgramReachabilityBuilder>());
        Assert.Equal([EmissionFixtures.Options, Reached.ReceiverFlow], _capabilities.ArgumentsOf<ICompilerReceiverFlowReportWriter>());
        Assert.Equal([EmissionFixtures.Options, Reached.ValueSets], _capabilities.ArgumentsOf<ICompilerValueSetReportWriter>());
        foreach (var call in _capabilities.Calls.Skip(3).Where(call => !call.Capability.Name.EndsWith("Factory", StringComparison.Ordinal)))
            Assert.Contains(Reached, call.Arguments);
        var javaScript = _capabilities.ArgumentsOf<IJavaScriptHostRequirementReporter>();
        Assert.Equal([preparation.World.JavaScriptHost, true], javaScript[2..]);
    }

    // Without options there is no artifact directory to write a report to.
    [Fact]
    public void ACompileWithoutOptionsWritesNoReport()
    {
        Builder().Analyze(EmissionFixtures.Snapshot, Preparation(options: null));

        Assert.DoesNotContain(_capabilities.Calls, call =>
            call.Capability == typeof(ICompilerReceiverFlowReportWriter) || call.Capability == typeof(ICompilerValueSetReportWriter));
    }

    [Theory]
    [InlineData(NewObjectNullCheckEliminationPolicy.Disabled, false)]
    [InlineData(NewObjectNullCheckEliminationPolicy.ConstructedObjects, true)]
    public void ReceiversAreProvenWhereNewObjectsNullChecksAreEliminated(NewObjectNullCheckEliminationPolicy policy, bool enabled)
    {
        var settings = EmissionFixtures.Settings() with { NewObjectNullCheckElimination = policy };

        Builder().Analyze(EmissionFixtures.Snapshot, Preparation(settings: settings));

        Assert.Equal(enabled, _capabilities.ArgumentsOf<IReceiverProverFactory>()[^1]);
    }

    // Only a collector with generations reads whether a constructor's this is young.
    [Fact]
    public void ACollectorWithGenerationsHasYoungConstructorsProvenAfterTheReceivers()
    {
        var analysis = Builder().Analyze(EmissionFixtures.Snapshot, Preparation(generations: true));

        Assert.Same(Young, analysis.Program);
        Assert.Equal([NonNull], _capabilities.ArgumentsOf<IYoungConstructorProver>());
    }

    [Fact]
    public void NeedsAProgramAndItsPreparation()
    {
        Assert.Throws<ArgumentNullException>(() => Builder().Analyze(null!, Preparation()));
        Assert.Throws<ArgumentNullException>(() => Builder().Analyze(EmissionFixtures.Snapshot, null!));
    }

    private static CompilationPreparation Preparation(CompilerOptions? options = null, WasmOptimizationSettings? settings = null,
        bool javaScriptAsError = false, bool generations = false)
    {
        var program = EmissionFixtures.Preparation(Reached, settings);
        return new(program.ComponentContract, program.Entry, program.Exports, program.ReachabilityRoots,
            program.EntryPointArgumentFactory, program.EntryPointExit, program.OptimizationSettings, program.World)
        {
            Options = options,
            JavaScriptInteropAsError = javaScriptAsError,
            CollectorHasGenerations = generations,
        };
    }

    private CompilationAnalysisBuilder Builder() => new(
        _capabilities.Of<IProgramReachabilityBuilder>(new ProgramReachability(Reached, ValidationTestData.Types(),
            ValidationTestData.Fields(), ValidationTestData.Methods(), ValidationTestData.TypeClassifier(),
            _capabilities.Of<ITypeDefinitionResolver>(), _capabilities.Of<ITypeIdentityResolver>(),
            ValidationTestData.MethodInstances(), ValidationTestData.Symbols(), _capabilities.Of<IRuntimeIntrinsicRegistry>())),
        _capabilities.Of<IReachabilityInvariantValidator>(),
        _capabilities.Of<IComponentReachabilityValidator>(),
        _capabilities.Of<IPlainCoreModuleValidator>(),
        _capabilities.Of<IReceiverProverFactory>(_capabilities.Of<IReceiverProver>(NonNull)),
        _capabilities.Of<IUnlinkedNativeImportReporter>(),
        _capabilities.Of<IMissingMemberReporter>(),
        _capabilities.Of<IJavaScriptHostRequirementReporter>(),
        _capabilities.Of<IUnplannedAttributeQueryReporter>(),
        _capabilities.Of<IGenericRecursionReporter>(),
        _capabilities.Of<IUndefinedUnsafeAccessorReporter>(),
        _capabilities.Of<IUntypedDelegateMarshallingReporter>(),
        _capabilities.Of<IYoungConstructorProverFactory>(_capabilities.Of<IYoungConstructorProver>(Young)),
        _capabilities.Of<ICompilerReceiverFlowReportWriter>(),
        _capabilities.Of<ICompilerValueSetReportWriter>(),
        _capabilities.Of<IJsonEnumMemberNameValidator>(),
        _capabilities.Of<IFieldAttributeDescriptorReaderFactory>(_capabilities.Of<IFieldAttributeDescriptorReader>()));
}
