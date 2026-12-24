// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

// An argument is read in place when every use of it is one the use reader accepts. It is confined when it is used only in
// the entry block before anything that could collect, where no branch enters that block again, and a filter's funclet
// reads its captures from the parent's frame, which an argument in place is not in.
internal sealed class FieldArgumentUseScanner(IFieldArgumentUseReader uses, ILanePreservationClassifier preservation)
    : IFieldArgumentUseScanner
{
    private readonly IFieldArgumentUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly ILanePreservationClassifier _preservation = preservation ?? throw new ArgumentNullException(nameof(preservation));

    public ScannedFieldArgument? Scan(FieldArgumentScan scan, int argument, FieldArgument fieldArgument)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(fieldArgument);
        var forwards = ImmutableArray.CreateBuilder<ForwardedUse>();
        var returns = ImmutableArray.CreateBuilder<ReturnedUse>();
        var stores = ImmutableArray.CreateBuilder<StoredUse>();
        var reads = ImmutableArray.CreateBuilder<FieldReadUse>();
        // A branch back to the entry block reads the argument again after whatever collected on the way.
        var confined = !scan.Method.Blocks.Values.Any(block => block.Exit.GetSuccessors().Contains(scan.Method.EntryBlock));
        foreach (var block in scan.Method.Blocks.Values)
        {
            var instructions = block.Instructions;
            var entry = block.Id == scan.Method.EntryBlock;
            var collectable = false;
            for (var index = 0; index < instructions.Length; index++)
            {
                var instruction = instructions[index];
                if (!_preservation.Preserves(instruction.Operation))
                {
                    collectable = true;
                }
                if (instruction.Operation is not (CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or
                        CilOperation.StoreArgument) || CilOperandReader.GetIndex(instruction) != argument)
                {
                    continue;
                }
                if (!entry || collectable)
                {
                    confined = false;
                }
                if (_uses.Read(scan, block, index, fieldArgument) is not { } use)
                {
                    return null;
                }
                forwards.AddRange(use.Forwards);
                returns.AddRange(use.Returns);
                stores.AddRange(use.Stores);
                reads.AddRange(use.Reads);
                foreach (var read in use.Reads)
                {
                    index = read.Last;
                }
            }
        }
        return !confined && scan.HasFilters
            ? null
            : new(new(forwards.ToImmutable(), returns.ToImmutable(), stores.ToImmutable(), reads.ToImmutable()), confined);
    }
}
