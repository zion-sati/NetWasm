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
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// Methods analyzed alone, as the early cutoff's actors read them.
internal static class EditedMethodFixtures
{
    public static readonly AssemblyIdentity App = new("App");

    // The attributes with which a host calls a method.
    public static TheoryData<string> HostEntries => new("JSExport", "WitExport", "WitPostReturn", "UnmanagedCallersOnly");

    public static MethodDefinitionModel Enter(MethodDefinitionModel method, string entry) => entry switch
    {
        "JSExport" => method with { JSExport = new("run") },
        "WitExport" => method with { WitExport = new("test:app/interface", "run") },
        "WitPostReturn" => method with { WitPostReturn = new("test:app/interface", "run") },
        "UnmanagedCallersOnly" => method with { NativeCallback = new([], null, false, false) },
        _ => throw new ArgumentOutOfRangeException(nameof(entry)),
    };

    public static MethodInstanceModel Method(int token, bool isVirtual = false)
    {
        var type = new EntityKey(App, 0x02000001);
        var definition = new MethodDefinitionModel(new(App, token), type, $"M{token:x}", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1)
        { IsVirtual = isVirtual };
        return new(definition, CliTypeIdentity.Named(App, "", "Unit", false), [], definition.Signature);
    }

    // An instantiation of a generic method.
    public static MethodInstanceModel Instantiation(int token)
    {
        var method = Method(token);
        return method with { Definition = method.Definition with { GenericArity = 1 }, MethodArguments = [method.DeclaringType] };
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

    // Edited methods, of which the last full compile did not have the appended ones.
    public static WrittenMethods Written(EditedMethods analyzed, params MethodInstanceModel[] appended) =>
        new(analyzed, appended.ToImmutableDictionary(method => method.CanonicalName, CompiledMethodKey.Of));

    // A last compile's program that has the methods and nothing else.
    public static UnitProgramFacts Program(params MethodInstanceModel[] methods) => new(
        [], methods.Where(method => !method.IsConstructed).ToDictionary(method => method.Definition.Key, method => method.CanonicalName),
        methods.Where(method => method.IsConstructed).Select(method => method.CanonicalName).ToHashSet(StringComparer.Ordinal),
        new Dictionary<string, ManagedByRefMethodEffects>(), new Dictionary<string, ImmutableArray<string>>());

    // A last compile's plans: its functions' indices, a sidecar descriptor at 42, and nothing else.
    public static UnitPlans Plans(UnitProgramFacts program, ImmutableDictionary<string, WasmFunctionIndex>? dispatches = null) => new(
        new(new(ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty, ImmutableDictionary<string, WasmFunctionIndex>.Empty,
                ImmutableDictionary<string, WasmFunctionIndex>.Empty, ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty)
        { SharedVirtualDispatches = dispatches ?? ImmutableDictionary<string, WasmFunctionIndex>.Empty },
            null!, new(new Dictionary<StructuredExceptionGroupKey, ExceptionGroupMetadata>(), [], [], new Dictionary<string, StaticInitializerGuard>(), 0)
            { SidecarDescriptorAddress = 42 }, null!, null!, null!, null!, null!, default, null!, null!, InstructionModulePlans.None),
        null!, program);

    public static EditedMethods Edited(DispatchCallSiteModel[] sites, params ReachableMethodAnalysis[] methods) => new([.. methods],
        new(sites.ToImmutableDictionary(site => site.Key, StringComparer.Ordinal), ImmutableDictionary<string, TypeTestSiteModel>.Empty), [])
    {
        Written = [.. methods.Select(static method => method.Body)],
        Contributions = methods.ToImmutableDictionary(method => method.Method.CanonicalName, _ => new InputFingerprint(7, 7),
            StringComparer.Ordinal),
    };

    public static ProgramMetadataServices Metadata(ITypeRepository? types = null, IMethodRepository? methods = null,
        IRuntimeIntrinsicRegistry? intrinsics = null, IReadOnlySet<EntityKey>? remaining = null, IFieldRepository? fields = null,
        ITypeDefinitionResolver? definitions = null) => new(types ?? ValidationTestData.Types(), fields ?? ValidationTestData.Fields(),
        methods ?? ValidationTestData.Methods(), ValidationTestData.Symbols(), ValidationTestData.TypeClassifier(), definitions!,
        new(() => intrinsics!))
        { RemainingTypes = remaining ?? new HashSet<EntityKey>() };

    // The answers of a last compile that kept only the given ones.
    public static UnitAnswers Last(params (UnitQueryKind Kind, string Key, object Answer)[] answers) =>
        UnitAnswers.Over(UnitStore.Empty, ValidationTestData.Methods(), ValidationTestData.Fields())
            .Overlaid(answers.ToDictionary(answer => (answer.Kind, answer.Key), answer => answer.Answer), new HashSet<string>());

    public static AnalyzedSites NoSites { get; } =
        new(ImmutableDictionary<string, DispatchCallSiteModel>.Empty, ImmutableDictionary<string, TypeTestSiteModel>.Empty);

    // Every method calls the given ones.
    internal sealed class CalledMethods(params MethodInstanceModel[] callees) : ICalledMethodReader
    {
        public IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, ProgramMetadataServices metadata) =>
            callees.Select(callee => new CalledMethod(ItemOf(callee), callee.Definition, callee.IsConstructed ? callee : null));

        public static InputFingerprint ItemOf(MethodInstanceModel callee) => new(9, (ulong)callee.Definition.Key.MetadataToken);
    }

    internal static CompilationPreparation Preparation(
        ReceiverFlowDispatchPolicy dispatch = ReceiverFlowDispatchPolicy.EveryVirtualCall) => new(
        ComponentBoundaryContract.Empty, new(Method(0x06000001).Definition, []), [], ReachabilityRoots.Empty, null, null,
        new WasmOptimizationSettings(FinalWasmOptimization.O0, ManagedOptimizationMode.Development,
            WasmInlineAnnotationSelection.SizeAware, WasmInlineAnnotationSelection.SizeAware)
        { ReceiverFlowDispatch = dispatch },
        PlatformWorldCapabilities.Of(false, false, false));
}
