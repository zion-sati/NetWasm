// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptBodyWriter(IKeptInstructionWriter instructions) : IKeptBodyWriter
{
    private readonly IKeptInstructionWriter _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));

    public void Write(CilMethodBody body, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Int(body.MaxStack);
        writer.Many(body.Locals, local => writer.Int((int)local));
        writer.Many(body.Instructions, instruction =>
        {
            _instructions.Write(instruction, writer);
            WriteOrigin(instruction, writer);
        });
        writer.Many(body.SuspensionPoints, point =>
        {
            writer.Int(point.State);
            writer.String(point.Place);
            writer.String(point.Kept);
        });
        writer.Bool(body.YoungThisAtEntry);
        writer.Many(body.NonNullArguments, writer.Int);
        writer.Many(body.NonNullFields, writer.Entity);
        writer.Many(body.EffectFreeCallees, writer.String);
        writer.Many(body.InlinedMethods, writer.String);
        writer.Bool(body.Inlining is not null);
        if (body.Inlining is { } inlining)
        {
            writer.Long(inlining.Time);
            writer.Long(inlining.Budget);
        }
        writer.Many(body.PinnedLocals, writer.Int);
        writer.Bool(body.InitializesLocals);
        writer.Bool(body.OptimizesAgain);
    }

    // Most instructions have none of it.
    private static void WriteOrigin(CilInstruction instruction, KeptProgramWriter writer)
    {
        var parts = (instruction.OriginalOffset is null ? 0 : KeptInstructionOrigins.OriginalOffset) |
            (instruction.SequencePointOffset is null ? 0 : KeptInstructionOrigins.SequencePoint) |
            (instruction.CallSite == 0 ? 0 : KeptInstructionOrigins.CallSite) |
            (instruction.InlinedFrom is null ? 0 : KeptInstructionOrigins.Inlined) |
            (instruction.Suspends ? KeptInstructionOrigins.Suspends : 0);
        writer.Int((int)parts);
        if (instruction.OriginalOffset is { } original) writer.Int(original);
        if (instruction.SequencePointOffset is { } point) writer.Int(point);
        if (instruction.CallSite != 0) writer.Long(instruction.CallSite);
        if (instruction.InlinedFrom is { } chain) Write(chain, writer);
    }

    private static void Write(InlineChain chain, KeptProgramWriter writer)
    {
        writer.String(chain.Method);
        writer.Optional(chain.Copied, writer.Method);
        writer.Optional(chain.Outer, outer => Write(outer, writer));
    }
}
