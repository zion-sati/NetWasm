// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A runtime-async method is named by its address where it is awaited and where it starts. The runtime compares the two and calls neither.
internal sealed class AwaitedMethodNameReader(IProgramItemHasher hasher) : ICalledMethodReader
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(metadata);
        var instructions = analysis.Body.Body.Instructions;
        var given = instructions.Zip(instructions.Skip(1)).Where(static pair => TakesName(pair.Second)).Select(static pair => pair.First.Offset).ToHashSet();
        return analysis.Instructions.CallSites
            .Where(site => site is { Operation: ManagedCallOperation.LoadFunction, ConstrainedType: null } && given.Contains(site.Key.InstructionOffset))
            .Select(site => new CalledMethod(_hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site)), site.Target.Definition, site.Target.IsConstructed ? site.Target : null));
    }

    private static bool TakesName(CilInstruction instruction) => RuntimeAsyncVirtualRequest.IsRuntimeAsyncCall(instruction, "CallDirect") ||
        RuntimeAsyncVirtualRequest.IsRuntimeAsyncCall(instruction, "TakeCallMode") || RuntimeAsyncVirtualRequest.IsRuntimeAsyncCall(instruction, "TakeVirtualCallMode");
}
