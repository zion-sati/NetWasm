// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// Methods analyzed alone, as the early cutoff's actors read them.
internal static class EditedMethodFixtures
{
    public static readonly AssemblyIdentity App = new("App");

    public static MethodInstanceModel Method(int token, bool isVirtual = false)
    {
        var type = new EntityKey(App, 0x02000001);
        var definition = new MethodDefinitionModel(new(App, token), type, $"M{token:x}", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1)
        { IsVirtual = isVirtual };
        return new(definition, CliTypeIdentity.Named(App, "", "Unit", false), [], definition.Signature);
    }

    public static ReachableMethodAnalysis Analysis(MethodInstanceModel method, params CilInstruction[] instructions) => new(
        method,
        ValidationTestData.ManagedMethodBody(
            instructions.Length == 0 ? [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())] : instructions,
            method.Definition, method),
        [], [], new([], [], [], [], [], [], [], [], [], [], []))
    {
        ReachableRegions = [],
    };

    public static EditedMethods Edited(params ReachableMethodAnalysis[] methods) => Edited([], methods);

    public static EditedMethods Edited(DispatchCallSiteModel[] sites, params ReachableMethodAnalysis[] methods) => new([.. methods],
        new(sites.ToImmutableDictionary(site => site.Key, StringComparer.Ordinal), ImmutableDictionary<string, TypeTestSiteModel>.Empty), [])
    {
        FlowFingerprints = methods.ToImmutableDictionary(method => method.Method.CanonicalName, _ => new InputFingerprint(7, 7),
            StringComparer.Ordinal),
    };

    public static ProgramMetadataServices Metadata() => new(ValidationTestData.Types(), ValidationTestData.Fields(),
        ValidationTestData.Methods(), ValidationTestData.Symbols(), ValidationTestData.TypeClassifier(), null!,
        new(static () => null!));

    // The answers of a last compile that kept only the given ones.
    public static UnitAnswers Last(params (UnitQueryKind Kind, string Key, object Answer)[] answers) =>
        UnitAnswers.Over(UnitStore.Empty, ValidationTestData.Methods(), ValidationTestData.Fields())
            .Overlaid(answers.ToDictionary(answer => (answer.Kind, answer.Key), answer => answer.Answer), new HashSet<string>());

    internal static CompilationPreparation Preparation() => new(
        ComponentBoundaryContract.Empty, new(Method(0x06000001).Definition, []), [], ReachabilityRoots.Empty, null, null,
        new WasmOptimizationSettings(FinalWasmOptimization.O0, ManagedOptimizationMode.Development,
            WasmInlineAnnotationSelection.SizeAware, WasmInlineAnnotationSelection.SizeAware)
        { ReceiverFlowDispatch = ReceiverFlowDispatchPolicy.EveryVirtualCall },
        PlatformWorldCapabilities.Of(false, false, false));
}
