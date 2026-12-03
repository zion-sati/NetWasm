// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;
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
        var program = services.GetRequiredService<INetWasmCompiler>().Compile(options).Program;
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(options.EntryAssemblyPath, options.ReferencePaths);
        var preparation = services.GetRequiredService<ICompilationPreparationBuilder>().Prepare(lease.Snapshot, options);

        var definitions = program.Methods
            .Where(pair => !pair.Value.Method.IsConstructed && pair.Value.Method.Definition.GenericArity == 0)
            .Select(pair => pair.Key)
            .ToArray();
        var edited = services.GetRequiredService<IEditedMethodAnalyzer>()
            .Analyze(lease.Snapshot, preparation, definitions, program.AllocatedTypes);
        var alone = edited.Methods;

        Assert.True(definitions.Length > 50, $"only {definitions.Length} methods were compared");
        Assert.Equal(definitions.Length, alone.Length);
        Assert.Empty(edited.Unanalyzed);
        // A method reading a field nothing writes analyzes differently alone, since the whole program folds the load
        // (a static field's, or an instance field's read through this); the early cutoff declines exactly those (it
        // reads the written fields the program keeps). GetType() of a value the program allocates one type for names
        // that type in the whole program (the sole allocated type reduction), which the cutoff's emission takes from the
        // last compile. Every other method analyzes alone as in the whole program.
        var written = program.WrittenFields ?? throw new InvalidOperationException("the fold did not run at O0");
        var fields = services.GetRequiredService<IFieldRepositoryFactory>().Create(lease.Snapshot);
        var typeDefinitions = services.GetRequiredService<ITypeDefinitionResolverFactory>().Create(lease.Snapshot);
        bool ReadsFoldedField(NetWasm.Compiler.Core.CilMethodBody body)
        {
            var instructions = body.Instructions;
            for (var index = 0; index < instructions.Length; index++)
            {
                if (instructions[index].Operation != NetWasm.Compiler.Core.CilOperation.LoadStaticField ||
                    index > 0 && instructions[index - 1].Operation == NetWasm.Compiler.Core.CilOperation.Volatile)
                {
                    continue;
                }
                var field = fields.GetField(NetWasm.Compiler.Core.CilOperands.FieldKey(instructions[index].Operand));
                if (!written.Contains(field.Key) &&
                    NetWasm.Compiler.Analysis.Constants.StaticFieldConstantLoads.HoldsFoldableDefault(field, typeDefinitions))
                {
                    return true;
                }
            }
            for (var index = 1; index < instructions.Length; index++)
            {
                if (instructions[index].Operation != NetWasm.Compiler.Core.CilOperation.LoadField ||
                    instructions[index - 1] is not
                    {
                        Operation: NetWasm.Compiler.Core.CilOperation.LoadArgument,
                        Operand: NetWasm.Compiler.Core.CilOperand.Index { Value: 0 },
                    })
                {
                    continue;
                }
                var field = fields.GetField(NetWasm.Compiler.Core.CilOperands.FieldKey(instructions[index].Operand));
                if (!field.IsStatic && !written.Contains(field.Key) &&
                    NetWasm.Compiler.Analysis.Constants.StaticFieldConstantLoads.Storage(field.SignatureType, typeDefinitions) is not null)
                {
                    return true;
                }
            }
            return false;
        }
        static bool OnlyNamesSoleTypes(NetWasm.Compiler.Core.CilMethodBody alone, NetWasm.Compiler.Core.CilMethodBody whole) =>
            alone.Instructions.Length == whole.Instructions.Length &&
            alone.Instructions.Zip(whole.Instructions).All(static pair =>
                $"{pair.First.Offset} {pair.First.Operation} {pair.First.Operand}" == $"{pair.Second.Offset} {pair.Second.Operation} {pair.Second.Operand}" ||
                pair.First.Operation == NetWasm.Compiler.Core.CilOperation.GetObjectType &&
                pair.Second is { Operation: NetWasm.Compiler.Core.CilOperation.GetObjectType, Operand: NetWasm.Compiler.Core.CilOperand.ExactType });
        var differing = alone
            .Where(analysis => Fingerprint(analysis.Body) != Fingerprint(program.Methods[analysis.Method.Definition.Key]) &&
                !ReadsFoldedField(analysis.Body.Body) &&
                !OnlyNamesSoleTypes(analysis.Body.Body, program.Methods[analysis.Method.Definition.Key].Body))
            .Select(analysis => analysis.Method.CanonicalName)
            .ToArray();
        Assert.True(differing.Length == 0,
            $"{differing.Length} of {definitions.Length} methods analyze differently alone: " +
            string.Join(", ", differing.Take(8)));

        // Their sites, resolved against the program's allocated types, are the program's, but for the calls receiver flow
        // dispatches: their targets are the receivers other methods bring them, which the cutoff takes from the last
        // compile (EarlyCutoffDeclineTests: AnEditThatKeepsTheReceiverFlowIsServed).
        var callers = alone.Select(analysis => analysis.Method.CanonicalName + "@").ToArray();
        bool Ours(string key) => callers.Any(caller => key.StartsWith(caller, StringComparison.Ordinal));
        var dispatch = program.DispatchCallSites.Where(pair => Ours(pair.Key)).ToArray();
        var typeTests = program.TypeTestSites.Where(pair => Ours(pair.Key)).ToArray();
        Assert.NotEmpty(dispatch);
        Assert.Equal(dispatch.Length, edited.Sites.DispatchCallSites.Count);
        Assert.Equal(typeTests.Length, edited.Sites.TypeTestSites.Count);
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
