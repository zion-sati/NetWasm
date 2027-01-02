// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ValueSets.Objects;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

// Follows the values of a whole program, with nothing the test does not name.
internal static class ProgramValueFlows
{
    public static ValueFlowRunner Runner(string? unseen = null, RuntimeIntrinsic? intrinsic = null)
    {
        var intrinsics = new Intrinsics(intrinsic);
        return new(new NoViews(), new Unseen(unseen), new NoneSet(), new UnfollowedClassFinder(),
            new ValueFlowEngineFactory(Summarizers(intrinsics: intrinsics), new MakeableTypeFinder(new Calls()), new Definitions(), new ArgumentTypeReader(),
                intrinsics, RunningBodies(intrinsics), new EntryCalled(), new Chains()));
    }

    private sealed class NoViews : IViewedTypeFinder
    {
        public IReadOnlySet<(CliTypeIdentity Type, bool Statics)> Find(IReceiverFlowProgramView view) =>
            ImmutableHashSet<(CliTypeIdentity Type, bool Statics)>.Empty;
    }

    private sealed class Unseen(string? reason) : IUnseenFieldValueReaderFactory, IUnseenFieldValueReader
    {
        public IUnseenFieldValueReader Create(ReachableProgram program, IReadOnlySet<(CliTypeIdentity Type, bool Statics)> viewed) => this;

        public string? Read(ValueField field) => reason;
    }

    private sealed class NoneSet : IAlwaysSetFieldFinder, IMembership<EntityKey>
    {
        public IMembership<EntityKey> Find(ReachableProgram program, IReadOnlyList<ManagedMethodBody> bodies) => this;

        public bool Contains(EntityKey item) => false;
    }

    // What Take is.
    private sealed class Intrinsics(RuntimeIntrinsic? known) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = known.GetValueOrDefault();
            return known is not null && method == Take.Definition.Key;
        }
    }
}
