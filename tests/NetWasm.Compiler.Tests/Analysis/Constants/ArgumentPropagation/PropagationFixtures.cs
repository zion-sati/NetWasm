// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;

internal static class PropagationFixtures
{
    // A static method int M<token>(parameters).
    internal static MethodInstanceModel Static(int token, params CliValueKind[] parameters)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, parameters);
        var method = Method(token);
        return method with { Definition = method.Definition with { Name = $"M{token}", Signature = signature }, Signature = signature };
    }

    internal static CilInstruction At(int offset, CilOperation operation, int argument) =>
        Instruction(offset, operation, new CilOperand.Index(argument));

    internal static CilInstruction Constant(int offset, int value) =>
        Instruction(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    internal static CilInstruction Branch(int offset, CilOperation operation, int target) =>
        Instruction(offset, operation, new CilOperand.BranchTarget(target));

    internal static ManagedMethodBody Bodied(MethodInstanceModel method, params CilInstruction[] instructions) =>
        Built(method, new CilMethodBody(method.Definition, 8, [], [.. instructions]) { MethodInstance = method });

    internal static ManagedMethodBody Built(MethodInstanceModel method, CilMethodBody body) => new(method, new(
        new ControlFlowGraphBuilderFactory().Create().Build(body), ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
        ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));

    // ldarg.0; ret
    internal static ManagedMethodBody Echo(int token, params CliValueKind[] parameters) =>
        Bodied(Static(token, parameters.Length == 0 ? [CliValueKind.I4] : parameters),
            At(0, CilOperation.LoadArgument, 0), Instruction(1, CilOperation.Return));

    internal static DispatchTargetModel Target(MethodInstanceModel method) => new(Owner, method);

    internal static DispatchCallSiteModel Site(int offset, MethodInstanceModel declaration, params MethodInstanceModel[] targets) =>
        new("Caller", offset, declaration, [.. targets.Select(Target)]);

    internal static ProgramDictionary<string, DispatchCallSiteModel> Sites(params DispatchCallSiteModel[] sites) =>
        sites.ToImmutableDictionary(static site => site.Key, StringComparer.Ordinal).ToProgramDictionary();

    internal static MethodPlaces Places(params MethodInstanceModel[] methods)
    {
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var position = 0; position < methods.Length; position++) positions.Add(methods[position].CanonicalName, position);
        return new(positions);
    }

    internal static ConstantCallEvaluation Call(MethodInstanceModel method, params ScalarConstant?[] arguments) =>
        new(method, [.. arguments]);

    internal static ScalarConstant Int(int value) => new ScalarConstant.Int32(value);

    internal static HashSet<ScalarConstant> Set(params int[] values) => [.. values.Select(Int)];

    internal static int[] Values(HashSet<ScalarConstant>? set) =>
        [.. set!.Cast<ScalarConstant.Int32>().Select(static constant => constant.Value).Order()];

    // Analyses a rewritten body as far as the reducer reads it: its control flow.
    internal sealed class RewrittenAnalyzer(List<string>? log = null) : IReachableMethodAnalyzer
    {
        public ReachableMethodAnalysis Analyze(ReachableMethodRequest request)
        {
            log?.Add("analyze");
            return new(request.Method, Built(request.Method, request.RewrittenBody!), [], [], new([], [], [], [], [], [], [], [], [], [], []))
            {
                ReachableRegions = [],
            };
        }
    }

    // MethodPlaces and the rest name their arrays by place; this is a call list's targets as the resolver gives them.
    internal static int[]?[] Targets(params int[]?[] targets) => targets;
}
