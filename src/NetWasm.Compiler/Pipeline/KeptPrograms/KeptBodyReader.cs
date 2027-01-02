// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptBodyReader(IKeptInstructionReader instructions) : IKeptBodyReader
{
    private readonly IKeptInstructionReader _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));

    public CilMethodBody Read(MethodInstanceModel method, MethodBodyFacts facts, KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(reader);
        return new(method.Definition, reader.Int(), reader.Many(() => (CliValueKind)reader.Int()), reader.Many(() => ReadOrigin(_instructions.Read(reader), reader)))
        {
            MethodInstance = method,
            LocalSignatureTypes = facts.LocalTypes,
            ExceptionRegions = facts.ExceptionRegions,
            MissingMember = facts.MissingMember,
            GenericRecursion = facts.GenericRecursion,
            UndefinedAccessor = facts.UndefinedAccessor,
            AskedAttributes = facts.AskedAttributes,
            AskedMembers = facts.AskedMembers,
            SuspensionPoints = reader.Many(() => new SuspensionPoint(reader.Int(), reader.String(), reader.String())),
            YoungThisAtEntry = reader.Bool(),
            NonNullArguments = [.. reader.Many(reader.Int)],
            NonNullFields = [.. reader.Many(reader.Entity)],
            EffectFreeCallees = [.. reader.Many(reader.String)],
            InlinedMethods = [.. reader.Many(reader.String)],
            Inlining = reader.Bool() ? new InliningCost(reader.Long(), reader.Long()) : null,
            PinnedLocals = [.. reader.Many(reader.Int)],
            InitializesLocals = reader.Bool(),
            OptimizesAgain = reader.Bool(),
        };
    }

    private static CilInstruction ReadOrigin(CilInstruction instruction, KeptProgramReader reader)
    {
        var parts = (KeptInstructionOrigins)reader.Int();
        if (parts == KeptInstructionOrigins.None) return instruction;
        return instruction with
        {
            OriginalOffset = parts.HasFlag(KeptInstructionOrigins.OriginalOffset) ? reader.Int() : null,
            SequencePointOffset = parts.HasFlag(KeptInstructionOrigins.SequencePoint) ? reader.Int() : null,
            CallSite = parts.HasFlag(KeptInstructionOrigins.CallSite) ? reader.Long() : 0,
            InlinedFrom = parts.HasFlag(KeptInstructionOrigins.Inlined) ? ReadChain(reader) : null,
            Suspends = parts.HasFlag(KeptInstructionOrigins.Suspends),
        };
    }

    private static InlineChain ReadChain(KeptProgramReader reader) => new(reader.String(), null)
    {
        Copied = reader.Optional(reader.Method),
        Outer = reader.Optional(() => ReadChain(reader)),
    };
}
