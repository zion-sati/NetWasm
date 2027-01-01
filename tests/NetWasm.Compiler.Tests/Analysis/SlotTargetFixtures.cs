// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

/// <summary>Two virtual methods of a contract that every type here fulfills, and one of another that none does.</summary>
internal static class SlotTargetFixtures
{
    private static readonly AssemblyIdentity Assembly = new("Tests");
    public static readonly CliTypeIdentity Contract = Type("Contract"), Foreign = Type("Foreign"), Bound = Type("Bound");
    public static readonly CliTypeIdentity First = Type("A"), Second = Type("B"), Third = Type("C"), Abstract = Type("D");
    public static readonly MethodInstanceModel Run = Method(Contract, 2, "Run"), Again = Method(Contract, 3, "Again"), Elsewhere = Method(Foreign, 4, "Elsewhere");

    public static IDispatchCandidateIndexFactory Candidates { get; } = new DispatchCandidateIndexFactory(new Relationships(), UnboundedTypeRelationshipKeys.Instance);

    public static ReachabilityDispatch Site(string key, MethodInstanceModel method, CilOperation operation = CilOperation.CallVirtual, CliTypeIdentity? bound = null) =>
        new(key, new DispatchDeclaration("Tests.Caller::Run", 1, method, operation, bound));

    public static DispatchSlot Slot(MethodInstanceModel method, CilOperation operation = CilOperation.CallVirtual) => new(operation, method.CanonicalName);

    public static IEnumerable<CliTypeIdentity> Receivers(IEnumerable<DispatchTargetModel> targets) => targets.Select(static target => target.ReceiverType);

    private static MethodInstanceModel Method(CliTypeIdentity type, int token, string name)
    {
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 1), name, false, MethodSignatureModel.Create(CliValueKind.Void), 0) { IsVirtual = true };
        return new(definition, type, [], definition.Signature);
    }

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(Assembly, "Tests", name, isValueType: false);

    private sealed class Relationships : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(target == Contract || target == Bound && (candidate == First || candidate == Second) ? TypeRelationshipCharacteristics.Hierarchy : TypeRelationshipCharacteristics.None);
    }

    // An abstract type answers nothing. Remembers what it was asked, from any thread.
    public sealed class Resolver : IDeclarationTargetResolver
    {
        public ConcurrentQueue<(string Method, string Receiver)> Asked { get; } = [];

        public DispatchTargetModel? Resolve(DispatchDeclaration declaration, CliTypeIdentity receiver)
        {
            Asked.Enqueue((declaration.Declaration.Definition.Name, receiver.FullName!));
            return receiver == Abstract ? null : new(receiver, declaration.Declaration);
        }
    }

    public sealed class CountedIndexes : IDispatchCandidateIndexFactory
    {
        public int Count { get; private set; }

        public IDispatchCandidateIndex Create()
        {
            Count++;
            return Candidates.Create();
        }
    }
}
