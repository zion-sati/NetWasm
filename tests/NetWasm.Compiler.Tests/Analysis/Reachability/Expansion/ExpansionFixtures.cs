// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

internal static class ExpansionFixtures
{
    public static readonly AssemblyIdentity Assembly = new("ExpansionFixture");

    public static MethodInstanceModel Instance(string name, CliTypeIdentity owner, int token) =>
        new(Definition(name, new EntityKey(Assembly, 0x02000001), token), owner, [], MethodSignatureModel.Create(CliValueKind.Void));

    public static MethodDefinitionModel Definition(string name, EntityKey owner, int token) =>
        new(new EntityKey(Assembly, token), owner, name, name == ".cctor", MethodSignatureModel.Create(CliValueKind.Void), 1);
}

// A closure's session over a small world of types: every method is one the import classifier handles.
internal sealed class ExpansionSession
{
    public ExpansionSession(bool failedChecksTrap = false)
    {
        World = new World();
        Session = new ReachabilitySession(Ledger, new ReachableMethodAnalysisSession(World, World, new Lifetime()), World, World,
            ImmutableHashSet<EntityKey>.Empty, null, null, World, null!, World, World, World, World, World, World, World,
            new NullableTypeResolver(), World, World, World, World, World, World,
            failedChecksTrap ? new TrappingFailedChecks() : new ThrowingFailedChecks(), new RuntimeAllocationMethodFinder());
    }

    public ReachabilityLedger Ledger { get; } = new();

    public ReachabilitySession Session { get; }

    public World World { get; }

    private sealed class Lifetime : IDisposable
    {
        public void Dispose()
        {
        }
    }
}

internal sealed class World : IReachableMethodPrefetcher, IReachableMethodBatchAnalyzer, IGenericCycleSession, IDispatchCandidateIndex,
    IReachabilityImportClassifier, IMethodInitializationTriggerClassifier, IIntrinsicAddressBodyPlanner, IModuleInitializerResolver,
    IDelegateTypeRecognizer, IFinalizerResolver, IMethodInstanceResolver, IMethodRepository, ITypeRepository, ITypeInitializerResolver,
    ITypeFinder, ITypeDefinitionResolver, ITypeIdentityResolver, ISymbolFormatter
{
    private readonly Dictionary<EntityKey, (TypeDefinitionModel Definition, CliTypeIdentity Identity)> _types = [];
    private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = [];
    private readonly Dictionary<CliTypeIdentity, EntityKey> _constructed = [];
    private int _nextType = 0x02000000;
    private int _nextMethod = 0x06000000;

    public HashSet<CliTypeIdentity> Delegates { get; } = [];

    // The methods whose calls run their class's static constructor first.
    public HashSet<EntityKey> Triggers { get; } = [];

    public Dictionary<CliTypeIdentity, MethodInstanceModel> Finalizers { get; } = [];

    public (EntityKey Key, CliTypeIdentity Identity) Define(string fullName, int genericArity = 0, params string[] methods)
    {
        var key = new EntityKey(Assembly, ++_nextType);
        var split = fullName.LastIndexOf('.');
        var keys = methods.Select(name =>
        {
            var method = Definition(name, key, ++_nextMethod);
            _methods.Add(method.Key, method);
            return method.Key;
        }).ToImmutableArray();
        var definition = new TypeDefinitionModel(key, fullName[..split], fullName[(split + 1)..], false, [], keys)
        {
            GenericArity = genericArity,
        };
        var identity = CliTypeIdentity.Named(Assembly, definition.Namespace, definition.Name, isValueType: false);
        _types.Add(key, (definition, identity));
        return (key, identity);
    }

    // The method in place of the one its key names.
    public void Declare(MethodDefinitionModel method) => _methods[method.Key] = method;

    // A constructed type of the definition.
    public void Alias(CliTypeIdentity constructed, EntityKey definition) => _constructed.Add(constructed, definition);

    public TypeDefinitionModel FindType(string fullName, string feature) =>
        _types.Values.Single(type => $"{type.Definition.Namespace}.{type.Definition.Name}" == fullName).Definition;

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
        _constructed.TryGetValue(identity, out var definition)
            ? _types[definition].Definition
            : _types.Values.Single(type => type.Identity.Equals(identity)).Definition;

    public TypeDefinitionModel GetTypeDefinition(EntityKey key) => _types[key].Definition;

    public CliTypeIdentity GetTypeIdentity(EntityKey type) => _types[type].Identity;

    public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

    public MethodDefinitionModel? Resolve(TypeDefinitionModel type) =>
        type.Methods.Select(GetMethod).SingleOrDefault(static method => method.Name == ".cctor");

    public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
        int ilOffset, CliGenericContext? genericContext = null)
    {
        var method = _methods[new EntityKey(source, metadataToken)];
        var owner = _types[method.DeclaringType].Identity;
        if (genericContext is { TypeArguments.IsEmpty: false }) owner = CliTypeIdentity.GenericInstantiation(owner, genericContext.Value.TypeArguments);
        return new(method, owner, [], method.Signature);
    }

    public string Format(EntityKey key) => key.ToString();

    public string Format(MethodDefinitionModel method) => method.Name;

    public MethodInstanceModel? Resolve(CliTypeIdentity allocatedType) => Finalizers.GetValueOrDefault(allocatedType);

    public bool Recognize(CliTypeIdentity type) => Delegates.Contains(type);

    public ReachabilityImportAnalysis Classify(ReachabilityImportRequest request) =>
        new(true, [], [], [], [], [], [], null, null, [], null);

    public bool Classify(MethodDefinitionModel method) => Triggers.Contains(method.Key);

    public ReachableMethodRequest? Plan(MethodInstanceModel method) => null;

    public bool TryResolve(AssemblyIdentity assembly, out MethodDefinitionModel initializer)
    {
        initializer = null!;
        return false;
    }

    public ImmutableArray<DispatchCandidate> Index(DispatchDeclarationCandidate candidate) => [];

    public ImmutableArray<DispatchCandidate> Index(DispatchReceiverCandidate candidate) => [];

    public CilMethodBody? Admit(MethodInstanceModel method, IEnumerable<string> parents) => null;

    public void Prefetch(ReachableMethodRequest request)
    {
    }

    public IEnumerable<ReachableMethodAnalysis> Analyze(ImmutableArray<ReachableMethodRequest> requests) => [];
}
