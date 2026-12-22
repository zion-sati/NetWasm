// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

internal sealed class FakeArrayMethods : IArrayLoopMethodResolver
{
    public List<(string Name, CliTypeIdentity Element)> Resolved { get; } = [];

    public MethodInstanceModel Resolve(string name, CliTypeIdentity element)
    {
        Resolved.Add((name, element));
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        return new(new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), name, true, signature, 0),
            CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "ArrayLoops", isValueType: false), [element],
            signature);
    }
}

internal sealed class FakeStarts(int? start) : ILoopStartReader
{
    public List<(int Jump, int Counter)> Read { get; } = [];

    int? ILoopStartReader.Read(ImmutableArray<CilInstruction> instructions, int jump, int counter, LoopFacts facts)
    {
        Read.Add((jump, counter));
        return start;
    }
}

internal sealed class FakeProver(bool proved) : IIterationBoundsProver
{
    public List<(int? Start, CilInstruction[] End, CilInstruction[] Arrays)> Proved { get; } = [];

    public bool Prove(LoopFacts facts, int? start, CilInstruction[] end, CilInstruction[] arrays)
    {
        Proved.Add((start, end, arrays));
        return proved;
    }
}
