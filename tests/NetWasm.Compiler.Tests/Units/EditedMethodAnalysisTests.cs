// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// The early cutoff re-analyses only edited methods. At O0's defaults no analysis crosses
// methods but receiver flow, so a method analyzed alone must equal its analysis within the whole program, and its sites
// the program's but for the calls the flow dispatches.
public sealed class EditedMethodAnalysisTests
{
    [Fact]
    public void EveryMethodAnalyzedAloneEqualsItsWholeProgramAnalysis()
    {
        using var assets = TestAssets.Create();
        var options = new CompilerOptions(assets.CompileOptimizedSource("EditedMethods", CompiledUnitRestoreTests.BaseSource),
            [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var program = NetWasmCompiler.Compile(services, options).Program;
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths);
        var preparation = services.GetRequiredService<ICompilationPreparationBuilder>().Prepare(lease.Snapshot, options);

        var definitions = program.Methods
            .Where(pair => !pair.Value.Method.IsConstructed && pair.Value.Method.Definition.GenericArity == 0)
            .Select(pair => pair.Key)
            .ToArray();
        var edited = services.GetRequiredService<IEditedMethodAnalyzerFactory>()
            .Create(lease.Snapshot, preparation, CompilationInputs.Empty).Methods.Analyze([.. definitions.Select(static key => new NetWasm.Compiler.Pipeline.EarlyCutoffs.WrittenMethod(key))],
                new(program.AllocatedTypes, program.Methods.Keys.ToDictionary(static key => key, static key => key.ToString())));
        var alone = edited.Methods;

        Assert.True(definitions.Length > 50, $"only {definitions.Length} methods were compared");
        Assert.Equal(definitions.Length, alone.Length);
        Assert.Empty(edited.Unanalyzed);
        // A method reading a field nothing writes analyzes differently alone, since the whole program reads it as its
        // default (a static field's load, or an instance field's of a class through any receiver, per instantiation);
        // the early cutoff declines exactly those, by the same check on the writes the program records. Nor does it serve one
        // that only a full compile decides (EditedMethods.Undecided). Every other method analyzes alone as in the whole program.
        var writes = program.FieldWrites ?? throw new InvalidOperationException("the folds did not run at O0");
        var fields = services.GetRequiredService<IFieldRepositoryFactory>().Create(lease.Snapshot);
        var types = services.GetRequiredService<ITypeRepositoryFactory>().Create(lease.Snapshot);
        var typeDefinitions = services.GetRequiredService<ITypeDefinitionResolverFactory>().Create(lease.Snapshot);
        var foldedReads = new NetWasm.Compiler.Analysis.Constants.FoldedFieldReadFinderFactory().Create(fields, types, typeDefinitions);
        bool ReadsFoldedField(NetWasm.Compiler.Core.CilMethodBody body) =>
            foldedReads.Find(body.Instructions, writes.Written, writes.Instances) is not null;
        // The cutoff serves an edit only to a method reading no such field; so do the comparisons below. (A fold can take
        // more of such a method: NumberFormatInfo.GetInstance's GetProviderNonNull, which reads CultureInfo._numInfo,
        // loses its GetFormat call, which becomes a throw, only while _numInfo reads fold.)
        var served = alone.Zip(edited.Written).Where(pair => !ReadsFoldedField(pair.Second.Body) && !edited.Undecided.Contains(pair.First.Method.CanonicalName)).Select(static pair => pair.First).ToArray();
        Assert.True(served.Length * 10 >= alone.Length * 9, $"only {served.Length} of {alone.Length} methods read no folded field");
        var differing = served
            .Where(analysis => Fingerprint(analysis.Body) != Fingerprint(program.Methods[analysis.Method.Definition.Key]))
            .Select(analysis => analysis.Method.CanonicalName)
            .ToArray();
        Assert.True(differing.Length == 0,
            $"{differing.Length} of {definitions.Length} methods analyze differently alone: " +
            string.Join(", ", differing.Take(8)));

        // Their sites, resolved against the program's allocated types, are the program's, but for the calls receiver flow
        // dispatches: their targets are the receivers other methods bring them, which the cutoff takes from the last
        // compile (EarlyCutoffDeclineTests: AnEditThatKeepsTheReceiverFlowIsServed).
        var callers = served.Select(analysis => analysis.Method.CanonicalName + "@").ToArray();
        bool Ours(string key) => callers.Any(caller => key.StartsWith(caller, StringComparison.Ordinal));
        var dispatch = program.DispatchCallSites.Where(pair => Ours(pair.Key)).ToArray();
        var typeTests = program.TypeTestSites.Where(pair => Ours(pair.Key)).ToArray();
        Assert.NotEmpty(dispatch);
        Assert.Equal(dispatch.Length, edited.Sites.DispatchCallSites.Keys.Count(Ours));
        Assert.Equal(typeTests.Length, edited.Sites.TypeTestSites.Keys.Count(Ours));
        foreach (var (key, site) in dispatch)
        {
            if (NetWasm.Compiler.Analysis.ReceiverFlow.ReceiverFlowDispatchGate.Gates(
                    NetWasm.Compiler.ComponentModel.Optimization.ReceiverFlowDispatchPolicy.EveryVirtualCall,
                    NetWasm.Compiler.Core.CilOperation.CallVirtual, site.Declaration, receiverBound: null))
                continue;
            Assert.True(Fingerprint(site) == Fingerprint(edited.Sites.DispatchCallSites[key]), $"dispatch site {key} differs");
        }
        foreach (var (key, site) in typeTests)
            Assert.True(Fingerprint(site) == Fingerprint(edited.Sites.TypeTestSites[key]), $"type test {key} differs");
    }

    private static UnitFingerprint Fingerprint(NetWasm.Compiler.Core.DispatchCallSiteModel site)
    {
        var builder = new UnitFingerprintBuilder();
        builder.Add(site);
        return builder.Finish();
    }

    private static UnitFingerprint Fingerprint(NetWasm.Compiler.Core.TypeTestSiteModel site)
    {
        var builder = new UnitFingerprintBuilder();
        builder.Add(site);
        return builder.Finish();
    }

    private static UnitFingerprint Fingerprint(NetWasm.Compiler.ControlFlow.ManagedMethodBody body)
    {
        var builder = new UnitFingerprintBuilder();
        builder.Add(body);
        return builder.Finish();
    }
}
