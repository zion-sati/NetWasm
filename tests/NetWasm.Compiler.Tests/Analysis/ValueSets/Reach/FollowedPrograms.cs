// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Reach;

// Runs the engine over bodies that make up a program.
internal static class FollowedPrograms
{
    public static ValueFlowResult Run(View view, bool onlyFeasibleArms = true, bool followsReferences = false, MethodInstanceModel? intrinsic = null,
        MethodInstanceModel? called = null, string? unseen = null, bool alwaysSet = false, CliTypeIdentity[]? made = null, string? entryCalled = null,
        RuntimeIntrinsic intrinsicKind = RuntimeIntrinsic.RunClassConstructor, CliTypeIdentity[]? reflectedStatics = null, bool constructed = false)
    {
        var calls = new Renamed(called);
        var intrinsics = new Intrinsics(intrinsic, intrinsicKind);
        return new ValueFlowEngineFactory(Summarizers(calls, intrinsics: intrinsics), new MakeableTypeFinder(calls), new Definitions(), new ArgumentTypeReader(), intrinsics,
            RunningBodies(intrinsics), new EntryCalled(entryCalled), new Chains())
            .Create(view, new(made ?? [], reflectedStatics ?? []), new Unseen(unseen), new AlwaysSet(alwaysSet), new AlwaysSet(constructed), new("", followsReferences, onlyFeasibleArms)).Run();
    }

    // Calls the given method where a body names the one of its name.
    private sealed class Renamed(MethodInstanceModel? called) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            (instruction.Operand as CilOperand.MethodInstance)?.Value is { } named && named.CanonicalName == called?.CanonicalName
                ? called
                : (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }

    private sealed class Unseen(string? reason) : IUnseenFieldValueReader
    {
        public string? Read(ValueField field) => reason;
    }

    private sealed class AlwaysSet(bool always) : IMembership<EntityKey>
    {
        public bool Contains(EntityKey item) => always;
    }

    private sealed class Intrinsics(MethodInstanceModel? intrinsic, RuntimeIntrinsic kind) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic found)
        {
            found = kind;
            return method == intrinsic?.Definition.Key;
        }
    }

    // Main is called from outside, with every method that has a body.
    internal sealed class View(ManagedMethodBody[] bodies) : IReceiverFlowProgramView
    {
        public Dictionary<string, DispatchTargetList> Targets { get; } = [];

        public IEntryLookup<string, ManagedMethodBody> MethodBodies { get; } =
            Lookups.Of(bodies.ToDictionary(static body => body.Method.CanonicalName));

        public IEnumerable<ManagedMethodBody> Bodies => bodies;

        public IMembership<string> DispatchSites => Lookups.Of(Targets.Keys.ToHashSet());

        public IEntryLookup<string, DispatchTargetList> DispatchTargets => Lookups.Of(Targets);

        public IEntryLookup<object, IReadOnlyCollection<DispatchTargetModel>> CurrentTargets =>
            throw new InvalidOperationException("The lists do not grow.");

        public IEnumerable<MethodInstanceModel> Boundaries { get => field.Prepend(Main); init; } = [];

        public IEnumerable<MethodInstanceModel> Entries { get; init; } = [];

        public IEnumerable<MethodInstanceModel> Callables { get; init; } = [];

        public IEnumerable<CliTypeIdentity> MarshalledStructures => throw new InvalidOperationException("Their fields are not followed.");

        public ReceiverFlowGuards Guards => throw new InvalidOperationException("A finished program has none.");
    }
}
