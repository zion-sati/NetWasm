// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

internal static class TypeSwitchFoldTestSupport
{
    internal static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, false);

    // A static method of the given type, by its name.
    internal static MethodInstanceModel Method(string declaringType, string name, int token)
    {
        var separator = declaringType.LastIndexOf('.');
        var owner = CliTypeIdentity.Named(Assembly, declaringType[..separator], declaringType[(separator + 1)..], false);
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000000 + token), name, true, signature, 1),
            owner, [], signature);
    }

    internal static ManagedMethodBody Managed(MethodInstanceModel method, CilMethodBody body)
    {
        body = body with { Method = method.Definition, MethodInstance = method };
        return new(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    internal static ReachableProgram ProgramOf(params ManagedMethodBody[] methods) => new(null,
        methods.ToImmutableDictionary(method => method.Method.Definition.Key).ToProgramDictionary(),
        [], [], [], [], [], [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
        ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    // An instruction analysis that adds nothing.
    internal static ReachabilityInstructionAnalysis Facts() => new([], [], [], [], [], [], [], [], [], [], []);

    // A comparison's group with nothing in it, inside the given group (-1 for none).
    internal static TypeSwitchGroup Group(CliTypeIdentity type, int parent = -1) =>
        new(new TypeComparisonSite(type, [], []), parent, Facts(), [], []);

    internal static ReachableMethodAnalysis MethodAnalysis(params TypeSwitchGroup[] groups) => MethodAnalysis(1, groups);

    // Fixture.Owner::Resolve's analysis (a method per token) with the groups.
    internal static ReachableMethodAnalysis MethodAnalysis(int token, params TypeSwitchGroup[] groups) =>
        MethodAnalysis(Method("Fixture.Owner", "Resolve" + token, token), groups);

    // The method's analysis with the groups.
    internal static ReachableMethodAnalysis MethodAnalysis(MethodInstanceModel method, params TypeSwitchGroup[] groups)
    {
        var body = Managed(method, new CilMethodBody(method.Definition, 1, [],
            [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())]));
        return new(method, body, [], [], Facts()) { ReachableRegions = [], TypeSwitchGroups = [.. groups] };
    }

    // A finished closure's ledger: the analyses filed, the types made, and the seen types planned.
    internal static TypeSwitchLedger Finished(CliTypeIdentity[] made, params ReachableMethodAnalysis[] analyses)
    {
        var ledger = new TypeSwitchLedger();
        foreach (var analysis in analyses) ledger.File(analysis);
        foreach (var type in made) ledger.See(type);
        ledger.TakeUnplanned(default);
        ledger.Opening.Clear();
        return ledger;
    }

    // A later build's ledger in which the type can be made and nothing waits.
    internal static TypeSwitchLedger Made(CliTypeIdentity type)
    {
        var ledger = new TypeSwitchLedger();
        ledger.See(type);
        return ledger;
    }

    // The group opened, as TypeSwitchOpenings leaves it.
    internal static void Open(TypeSwitchLedger ledger, ReachableMethodAnalysis analysis, int group) =>
        ledger.Open(ledger.Methods[analysis.Method.CanonicalName], group);

    internal static ITypedStackValidator Stacks()
    {
        var program = new MethodFacts();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    internal sealed class Bodies
    {
        internal Dictionary<EntityKey, ManagedMethodBody> Methods { get; } = [];

        internal Dictionary<string, ManagedMethodBody> Constructed { get; } = new(StringComparer.Ordinal);

        internal TypeSwitchFoldRequest Request(TypeSwitchLedger ledger,
            ImmutableDictionary<string, CilMethodBody>? rewritten = null) =>
            new(ledger, default, Methods, Constructed, rewritten);
    }

    internal sealed class Rounds : ITypeSwitchFoldObserver
    {
        internal List<TypeSwitchFoldRound> Seen { get; } = [];

        public void Observe(TypeSwitchFoldRound round) => Seen.Add(round);
    }
}
