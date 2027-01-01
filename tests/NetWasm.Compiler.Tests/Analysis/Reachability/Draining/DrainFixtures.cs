// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Draining.DrainFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

internal static class DrainFixtures
{
    public static readonly AssemblyIdentity Assembly = new("DrainFixture");
    public static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Assembly, "Test", "Box", isValueType: false);
    public static readonly CliTypeIdentity Callback = CliTypeIdentity.Named(Assembly, "Test", "Callback", isValueType: false);

    public static MethodInstanceModel Method(string name, CliTypeIdentity? owner = null, ImmutableArray<CliTypeIdentity> arguments = default)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var type = owner ?? Box;
        // A method's canonical name is its type and token, so the token orders these methods by name.
        var key = new EntityKey(Assembly, 0x06000000 + System.Linq.Enumerable.Sum(name, static letter => (int)letter));
        var definition = new MethodDefinitionModel(key, new EntityKey(Assembly, 0x02000001), name, false, signature, 1)
        {
            GenericArity = arguments.IsDefault ? 0 : arguments.Length,
        };
        return new(definition, type, arguments.IsDefault ? [] : arguments, signature);
    }

    public static ReachabilityImportAnalysis Import(bool handled) => new(handled, [], [], [], [], [], [], null, null, [], null);

    public static ReachabilityInstructionAnalysis Instructions() =>
        new([], [], [], [], [], [], [], [], [], [], []);

    public static ReachableMethodAnalysis Analyzed(MethodInstanceModel method) =>
        new(method, null!, [], [], Instructions()) { ReachableRegions = [] };
}

// A closure's session over small fakes: discovery classifies every method as the test says.
internal sealed class DrainSession
{
    private readonly Fakes _fakes = new();

    public DrainSession()
    {
        Session = new ReachabilitySession(Ledger, new ReachableMethodAnalysisSession(_fakes, _fakes, new Lifetime()), _fakes, null!,
            ImmutableHashSet<EntityKey>.Empty, null, null, _fakes, null!, null!, _fakes, _fakes, _fakes, null!, null!, _fakes,
            null!, null!, null!, null!, null!, null!, null!, new ThrowingFailedChecks(), new RuntimeAllocationMethodFinder());
    }

    public ReachabilityLedger Ledger { get; } = new();

    public ReachabilitySession Session { get; }

    public Func<MethodInstanceModel, bool> Handled { set => _fakes.Handled = value; }

    public Func<ImmutableArray<ReachableMethodRequest>, IEnumerable<ReachableMethodAnalysis>> Analyze { set => _fakes.Analyze_ = value; }

    private sealed class Lifetime : IDisposable
    {
        public void Dispose()
        {
        }
    }

    private sealed class Fakes : IReachableMethodPrefetcher, IReachableMethodBatchAnalyzer, IGenericCycleSession,
        IReachabilityImportClassifier, IMethodInitializationTriggerClassifier, IIntrinsicAddressBodyPlanner, IModuleInitializerResolver,
        IDelegateTypeRecognizer
    {
        public Func<MethodInstanceModel, bool> Handled { get; set; } = static _ => false;
        public Func<ImmutableArray<ReachableMethodRequest>, IEnumerable<ReachableMethodAnalysis>> Analyze_ { get; set; } = static _ => [];

        public void Prefetch(ReachableMethodRequest request)
        {
        }

        public IEnumerable<ReachableMethodAnalysis> Analyze(ImmutableArray<ReachableMethodRequest> requests) => Analyze_(requests);

        public CilMethodBody? Admit(MethodInstanceModel method, IEnumerable<string> parents) => null;

        public ReachabilityImportAnalysis Classify(ReachabilityImportRequest request) => Import(Handled(request.Method));

        public bool Classify(MethodDefinitionModel method) => false;

        public ReachableMethodRequest? Plan(MethodInstanceModel method) => null;

        public bool TryResolve(AssemblyIdentity assembly, out MethodDefinitionModel initializer)
        {
            initializer = null!;
            return false;
        }

        public bool Recognize(CliTypeIdentity type) => type.Equals(Callback);
    }
}
