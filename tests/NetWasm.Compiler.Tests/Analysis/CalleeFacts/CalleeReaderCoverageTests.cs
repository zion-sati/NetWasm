// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;
using NetWasm.Compiler.Analysis.LoopInvariantFields;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tests.Analysis.CalleeFacts;

// An incremental compile without optimizations compiles an edited method alone where its contribution stays the same. So
// whatever such a compile reads of another method's body must be in that method's contribution: through CalleeReaders, whose
// every reader CallerViewFingerprinterFactory gives a fact.
public sealed class CalleeReaderCoverageTests
{
    [Fact]
    public void EveryReaderOfAnotherMethodsBodyIsInTheContribution()
    {
        var settings = new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()).Resolve(FinalWasmOptimization.O0);
        var composed = Composed(Analyzer(settings));
        var covered = Composed(composed.OfType<CallerViewFingerprinter>().First()).Where(ReadsBodies).Select(static part => part.GetType()).ToHashSet();

        var uncovered = composed.Where(ReadsBodies).Select(static part => part.GetType()).Distinct()
            .Where(type => !covered.Contains(type) && !(Idle.TryGetValue(type, out var idle) && idle(settings)))
            .Select(static type => type.FullName).Order(StringComparer.Ordinal).ToArray();

        Assert.NotEmpty(covered);
        Assert.True(uncovered.Length == 0, "Not in the contribution of the method read: " + string.Join(", ", uncovered));
    }

    // A program that takes edits calls its own methods: a caller that held a text one returns, or that it only throws, would have to be
    // compiled again with it. The others here tell of CoreLib's own methods, of type initializers, whose edits have rules of
    // their own, and of the generic parameters a method names, which its own instantiations hang on.
    [Fact]
    public void OnlyTheseReadWhatAPatchMayReplace()
    {
        var settings = new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()).Resolve(FinalWasmOptimization.O0);

        var raw = Composed(Composed(Analyzer(settings)).OfType<CallerViewFingerprinter>().First())
            .Where(static part => Fields(part.GetType()).Any(field => field.GetValue(part) is CalleeMethodBodyReader)).Select(static part => part.GetType().Name);

        Assert.Equal(["AcceleratedVectorAnswerReader", "EffectFreeTypeInitializerClassifier", "LastingMethodBodyReader", "NamedParameterReader", "StaticConstructorStoreReader"],
            raw.Distinct().Order(StringComparer.Ordinal));
    }

    // The readers of rewrites a compile without optimizations leaves out, each with the setting that leaves it out.
    private static readonly Dictionary<Type, Func<WasmOptimizationSettings, bool>> Idle = new()
    {
        [typeof(SimpleValueTypeAccessorCanonicalizer)] = static settings => settings.AddressTakenValuePromotion == AddressTakenValuePromotionPolicy.Disabled,
        [typeof(ConstantGetterReader)] = ReplacesNoObject,
        [typeof(ConstructorFieldStoreReader)] = ReplacesNoObject,
        [typeof(PureConstructorClassifier)] = static settings => settings.AllocationElimination == AllocationEliminationPolicy.Disabled,
        [typeof(DefaultComparerCallRewriter)] = KeepsVirtualCalls,
        [typeof(ExactTargetResolver)] = KeepsVirtualCalls,
        // Asked about a default comparer's method, and about a delegate's where a copy of its callee or a fused object holds it.
        [typeof(FirstArgumentReadDetector)] = static settings => KeepsVirtualCalls(settings) && ReplacesNoObject(settings) &&
            settings.KnownArgumentSpecialization == KnownArgumentSpecializationPolicy.Disabled,
        [typeof(ReturnedArrayTypeReader)] = KeepsVirtualCalls,
        [typeof(ManagedInliningResolver)] = InlinesNothing,
        [typeof(BuiltDefinitionReader)] = InlinesNothing,
        [typeof(FieldProjectionResolver)] = static settings => settings.LoopInvariantFieldHoisting == LoopInvariantFieldHoistingPolicy.Disabled,
        [typeof(KeptArgumentReader)] = static settings => ReplacesNoObject(settings) && settings.LoopStoreForwarding == LoopStoreForwardingPolicy.Disabled,
        // Reads for the reader above.
        [typeof(DirectCallCalleeBodyReader)] = static settings => ReplacesNoObject(settings) && settings.LoopStoreForwarding == LoopStoreForwardingPolicy.Disabled,
        [typeof(AddressEscapeReader)] = static settings => settings.LoopStoreForwarding == LoopStoreForwardingPolicy.Disabled,
        [typeof(StaticDataViewResolver)] = static settings => settings.StaticDataViewElimination == StaticDataViewEliminationPolicy.Disabled,
        // These read no other method's body themselves: the first makes the readers above, the second starts a method's own body.
        [typeof(MethodAnalysisParts)] = static _ => true,
        [typeof(StartingBodyReader)] = static _ => true,
    };

    private static bool ReplacesNoObject(WasmOptimizationSettings settings) => settings is
    {
        AllocationScalarReplacement: AllocationScalarReplacementPolicy.Disabled, AllocationElimination: AllocationEliminationPolicy.Disabled, ObjectFusionBudget: 0,
    };

    private static bool InlinesNothing(WasmOptimizationSettings settings) => settings.ManagedMethodInlining == ManagedMethodInliningPolicy.Disabled;

    private static bool KeepsVirtualCalls(WasmOptimizationSettings settings) => settings.Devirtualization == DevirtualizationPolicy.Disabled;

    // A reader whose bodies are recorded is covered: an edit of a method in the ledger is not compiled alone.
    private static bool ReadsBodies(object part) => part is not (CalleeMethodBodyReader or RecordingCalleeMethodBodyReader) &&
        Fields(part.GetType()).Any(field => (field.FieldType == typeof(ICalleeMethodBodyReader) || field.FieldType == typeof(IMethodBodyReader)) &&
            field.GetValue(part) is not RecordingCalleeMethodBodyReader);

    // Every part of the analysis reached from the root through fields, collections and delegates. The process's worker threads are
    // no part of it: their queue holds the work of every compilation running at the time.
    private static List<object> Composed(object root)
    {
        var found = new List<object>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<object>([root]);
        while (pending.TryPop(out var part))
        {
            if (part is LargeStackWorkRunner || !seen.Add(part)) continue;
            if (part is Delegate { Target: { } target }) pending.Push(target);
            if (part is Array items)
            {
                foreach (var item in items)
                    if (item is not null && Belongs(item.GetType())) pending.Push(item);
                continue;
            }
            if (Within(part.GetType(), "NetWasm.Compiler")) found.Add(part);
            foreach (var field in Fields(part.GetType()))
                if (field.GetValue(part) is { } value && Belongs(value.GetType())) pending.Push(value);
        }
        return found;
    }

    private static bool Belongs(Type type) => !type.IsEnum && (type.IsArray || type.IsGenericType && type.Namespace == "System" ||
        typeof(Delegate).IsAssignableFrom(type) || Within(type, "NetWasm.Compiler") || Within(type, "System.Collections"));

    private static bool Within(Type type, string space) => type.Namespace?.StartsWith(space, StringComparison.Ordinal) == true;

    private static IEnumerable<FieldInfo> Fields(Type type)
    {
        for (var at = type; at is not null; at = at.BaseType)
            foreach (var field in at.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                yield return field;
    }

    private static IWholeProgramAnalyzer Analyzer(WasmOptimizationSettings settings)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        return services.GetRequiredService<IWholeProgramAnalyzerFactory>().Create(
            new MetadataCompilationSnapshot([], new("App"), [], [], []),
            Unused<ITypeRepository>(), Unused<IFieldRepository>(), Unused<IMethodRepository>(), Unused<ITypeFinder>(), Unused<ITypeDefinitionResolver>(),
            Unused<ITypeIdentityResolver>(), Unused<IBaseTypeIdentityResolver>(), Unused<IImplementedInterfaceResolver>(), Unused<IMethodBodyReader>(),
            Unused<IMethodInstanceResolver>(), Unused<IMethodImplementationResolver>(), Unused<ISymbolFormatter>(), static _ => null,
            Unused<IRuntimeIntrinsicRegistry>(), settings, PlatformWorldCapabilities.None);
    }

    private static T Unused<T>() where T : class => EmissionFixtures.Fake<T>(static (_, _) => null);
}
