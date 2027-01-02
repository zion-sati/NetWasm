// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.FieldValues;

public sealed class UnseenFieldValueReaderTests
{
    private static readonly HashSet<(CliTypeIdentity, bool)> Nothing = [];

    // Each way a field can take a value no store in a body shows: missing one would keep out code that runs
    // (VALUE_SET_REACHABILITY_DESIGN.md, 4.2).
    [Fact]
    public void AFieldMayTakeAValueNoStoreShows()
    {
        Assert.Null(Unseen(new Facts(), KindField));
        Assert.Null(Unseen(new Facts(), StaticKind));
        Assert.Equal("a field the runtime writes", Unseen(new Facts { Runtime = true }, KindField));
        Assert.Equal("a field of a type the compiler or runtime builds", Unseen(new Facts { Built = true }, KindField));
        Assert.Equal("a field of a struct or of a class with a fixed layout", Unseen(new Facts { Default = null }, KindField));
        Assert.Equal("a static field with initial data",
            Unseen(new Facts(), StaticKind with { Definition = StaticKind.Definition with { InitialData = [1] } }));
        Assert.Equal("a field reflection can set", Unseen(new Facts(), KindField,
            ValidationTestData.Program() with { FieldDescriptors = ImmutableDictionary<string, FieldInstanceModel>.Empty.Add("kind", KindField) }));
        const string Viewed = "a field of a type viewed as another, or next to an offset address";
        Assert.Equal(Viewed, Unseen(new Facts(), KindField, viewed: [(Node, false)]));
        Assert.Null(Unseen(new Facts(), KindField, viewed: [(Node, true)]));
        Assert.Equal(Viewed, Unseen(new Facts(), StaticKind, viewed: [(Node, true)]));
    }

    [Fact]
    public void TheFirstReasonIsTheOneGiven()
    {
        Assert.Equal("first", new UnseenFieldValueReader([new Says(null), new Says("first"), new Says("second")]).Read(Named(KindField)));
        Assert.Null(new UnseenFieldValueReader([new Says(null)]).Read(Named(KindField)));
    }

    private static string? Unseen(Facts facts, FieldInstanceModel field, ReachableProgram? program = null, HashSet<(CliTypeIdentity, bool)>? viewed = null) =>
        new UnseenFieldValueReaderFactory(facts, facts, facts).Create(program ?? ValidationTestData.Program(), viewed ?? Nothing).Read(Named(field));

    private sealed class Says(string? reason) : IUnseenFieldValueRule
    {
        public string? Explain(ValueField field) => reason;
    }

    private sealed class Facts : IInstanceFieldDefaults, IRuntimeWrittenFields, IBuiltWithoutILBaseTypes
    {
        public bool Runtime { get; init; }

        public bool Built { get; init; }

        public CilInstruction? Default { get; init; } = Number(0);

        CilInstruction? IInstanceFieldDefaults.Default(FieldDefinitionModel field) => Default;

        public bool IsWritten(FieldDefinitionModel field) => Runtime;

        public bool Contains(EntityKey type) => Built;
    }
}
