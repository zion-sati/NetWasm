// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// What a full compile records of a dispatched call, an edited method's call has too: planned alone as in the program, or taken
// from the last compile's call.
public sealed class EditedCallSiteTests
{
    private const string Planned = nameof(EveryCallAloneIsAsInItsProgram);
    // The receivers other methods bring decide it, so the call takes the last compile's site whole.
    private const string Paired = nameof(EditedFlowCallPairer);

    private static readonly Dictionary<string, string> Members = new(StringComparer.Ordinal)
    {
        [nameof(DispatchCallSiteModel.Caller)] = Planned,
        [nameof(DispatchCallSiteModel.IlOffset)] = Planned,
        [nameof(DispatchCallSiteModel.Declaration)] = Planned,
        [nameof(DispatchCallSiteModel.Targets)] = Planned,
        [nameof(DispatchCallSiteModel.SharesObjectDispatch)] = Planned,
        [nameof(DispatchCallSiteModel.SlotUnimplemented)] = Planned,
        [nameof(DispatchCallSiteModel.OpenReceivers)] = Planned,
        [nameof(DispatchCallSiteModel.PreciseTargets)] = Paired,
        [nameof(DispatchCallSiteModel.BoundedTargets)] = Paired,
        [nameof(DispatchCallSiteModel.AuditedReceivers)] = Paired,
        [nameof(DispatchCallSiteModel.AuditMessage)] = Paired,
        [nameof(DispatchCallSiteModel.AuditFailure)] = Paired,
    };

    // A member someone adds fails here until it has its row.
    [Fact]
    public void EveryMemberHasItsRow() =>
        Assert.Equal(Members.Keys.Order(StringComparer.Ordinal), Properties().Select(static member => member.Name).Order(StringComparer.Ordinal));

    [Fact]
    public void EveryCallAloneIsAsInItsProgram()
    {
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var differing = new List<string>();

        Compare(static options => options, reached, differing);
        Compare(static options => options with { HotReloadAssemblies = ["EditedSteps"] }, reached, differing);
        Compare(static options => options with { ReceiverFlowAudit = true }, reached, differing);

        Assert.True(differing.Count == 0, $"{differing.Count} differ: {string.Join(", ", differing.Take(8))}");
        Assert.Equal(Members.Keys.Order(StringComparer.Ordinal),
            reached.Order(StringComparer.Ordinal));
    }

    private static void Compare(Func<CompilerOptions, CompilerOptions> build, HashSet<string> reached, List<string> differing)
    {
        using var assets = TestAssets.Create();
        var options = build(EditedProgramStepTests.Options(assets, assets.CompileOptimizedSource("EditedSteps", EditedProgramStepTests.Everything)));
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var program = NetWasmCompiler.Compile(services, options).Program;
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths);
        var preparation = services.GetRequiredService<ICompilationPreparationBuilder>().Prepare(lease.Snapshot, options);
        var analyzer = services.GetRequiredService<IEditedMethodAnalyzerFactory>().Create(lease.Snapshot, preparation, CompilationInputs.Empty).Methods;
        var kept = new EditedProgram(program.AllocatedTypes, program.Methods.Keys.ToDictionary(static key => key, static key => key.ToString()));
        var previous = program.MethodContributions.ToDictionary(static method => method.Key, static method => new MethodContributionRecord(
            method.Value.Definition.Assembly.Name, method.Value.Definition.MetadataToken, method.Value.Fingerprint)
        { FlowSites = method.Value.FlowSites },
            StringComparer.Ordinal);
        foreach (var member in Properties())
        {
            if (program.DispatchCallSites.Values.Any(site => Text(member, site) is not ("" or "False"))) reached.Add(member.Name);
        }
        foreach (var body in program.Methods.Values.Concat(program.ConstructedMethods.Values))
        {
            var alone = analyzer.Analyze([new(body.Method.Definition.Key, body.Method)], kept);
            // The methods whose edits compile in full: those with another number of calls, or undecided ones.
            if (!alone.Undecided.IsEmpty || !new EditedFlowCallPairer().Pair(alone, previous, preparation).Holds(out var calls, out _)) continue;
            var paired = calls.Calls.Select(static call => call.Planned.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var (key, planned) in alone.Sites.DispatchCallSites)
            {
                if (paired.Contains(key)) continue;
                if (program.DispatchCallSites.TryGetValue(key, out var site))
                    differing.AddRange(Properties().Where(member => Text(member, planned) != Text(member, site)).Select(member => $"{key}: {member.Name}"));
                else differing.Add($"{key}: no call");
            }
        }
    }

    // The members a site is given; the others follow from them.
    private static IEnumerable<PropertyInfo> Properties() =>
        typeof(DispatchCallSiteModel).GetProperties().Where(static member => member.SetMethod is not null);

    private static string Text(PropertyInfo member, DispatchCallSiteModel site) => member.GetValue(site) switch
    {
        ImmutableArray<DispatchTargetModel> { IsDefault: false } targets =>
            string.Join(";", targets.Select(static target => $"{target.ReceiverType.CanonicalName}:{target.Method.CanonicalName}")),
        ImmutableArray<CliTypeIdentity> { IsDefault: false } types => string.Join(";", types.Select(static type => type.CanonicalName)),
        ImmutableArray<CliTypeIdentity> or null => "",
        MethodInstanceModel method => method.CanonicalName,
        var value => value.ToString()!,
    };
}
