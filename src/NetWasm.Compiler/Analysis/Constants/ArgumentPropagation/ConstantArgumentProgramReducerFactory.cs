// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// Composes the constant argument reducer and its steps.
internal static class ConstantArgumentProgramReducerFactory
{
    public static IReachableProgramReducer Create(
        ICallArgumentConstantCollector arguments,
        INonNullReturnFinder returns,
        IMethodSpecializer rewrites,
        IReachableMethodAnalyzer analyzer,
        ICalledMethodResolver calls,
        IReachingStores argumentStores,
        IFieldRepository fields,
        IProgramContradictionRecorder contradictions,
        ConstantReliances reliances)
    {
        var inlined = new InlinedMethodOpener();
        var addresses = new ParameterAddressReadDecider(new SpanPropertyReadReader(calls), new ParameterFieldLoadReader());
        var reaches = new CallReachResolver();
        var callers = new ParameterCallerReader();
        return new ConstantArgumentProgramReducer(
            arguments,
            returns,
            reaches,
            new OpenMethodFinder(inlined),
            new UnseenSiteOpener(),
            new ParameterInputSolver(),
            new BrokenRelianceFinder(callers),
            new UnsettledRelianceFinder(callers),
            contradictions,
            new ConstantRelianceRecorder(),
            new ConstantArgumentSpecializer(
                new ReliedArgumentFinder(addresses),
                new StoredParameterLoadFinder(argumentStores),
                new ParameterSwitchPruner(new BranchOperandCounter(), new LoweredSwitchTestReader()),
                new ParameterNullTestDecider(),
                new ParameterTypeReadFinder(new BranchTargetFinder(), new TypeComparisonFolder()),
                new SpanLengthReadFinder(new SpanPropertyReadReader(calls), new SpanFieldReadReader(), new BranchTargetFinder()),
                new DefaultStructReadFinder(new UnchangedParameterReadFinder(addresses), new ParameterFieldLoadReader(), fields, new FreshFieldDefaultReader(), new BranchTargetFinder()),
                rewrites),
            new RewrittenCallReader(analyzer, inlined, arguments, reaches, new RemovedCallKeeper()),
            reliances);
    }
}
