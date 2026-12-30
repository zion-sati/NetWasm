// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

internal static class LocalValueFixtures
{
    internal static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    internal static readonly ITypedStackValidator Stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator())
        .Create(new IntegerCode.EmptyProgram(), new IntegerCode.EmptyProgram(), new IntegerCode.EmptyProgram());
    internal static readonly LocalMethodReader Methods = new(new AddressTakenVariableFinder());
    internal static readonly StoredLocalValueReader Stores = new(new PlainSumSignReader());
    internal static readonly HeldValueRunner Runner = new(Stores);
    internal static readonly LocalValueFlow Flow = new(Graphs, Runner, new HeldValueJoiner());

    internal static CliTypeIdentity Type(string name, CliValueKind kind = CliValueKind.I4) =>
        CliTypeIdentity.Primitive(name, kind, isValueType: kind != CliValueKind.ManagedReference);

    // A method of four ints.
    internal static CilMethodBody Ints(IntegerCode code, Func<IntegerCode, CilExceptionRegion[]>? regions = null) =>
        code.Body([.. Enumerable.Repeat(CliValueKind.I4, 4)], regions) with
        {
            LocalSignatureTypes = [.. Enumerable.Repeat(Type("i4"), 4)],
            InitializesLocals = true,
        };

    // By how much the first local is more than the second, or null where nothing says.
    internal static int? Distance(ImmutableArray<HeldValue> held, int first, int second) =>
        held[first].Class == held[second].Class ? held[first].Offset - held[second].Offset : null;
}
