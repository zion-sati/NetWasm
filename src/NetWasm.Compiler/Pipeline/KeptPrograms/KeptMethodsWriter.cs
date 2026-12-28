// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes the program's methods in its own order, each without its body: with what later stages read of every body.</summary>
internal sealed class KeptMethodsWriter(IKeptInstructionSelector selector, IKeptInstructionWriter instructions, IKeptBodyWriter bodies) : IKeptProgramPartWriter
{
    private readonly IKeptInstructionSelector _selector = selector ?? throw new ArgumentNullException(nameof(selector));
    private readonly IKeptInstructionWriter _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly IKeptBodyWriter _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public void Write(ReachableProgram program, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Many(program.Methods, pair =>
        {
            writer.Entity(pair.Key);
            Write(program, pair.Value, writer);
        });
        writer.Values(program.ConstructedMethods, body => Write(program, body, writer));
        writer.Values(program.MethodInstances, writer.Method);
    }

    private void Write(ReachableProgram program, ManagedMethodBody body, KeptProgramWriter writer)
    {
        var facts = body.Facts;
        writer.Method(body.Method);
        writer.Many(facts.LocalTypes, writer.Type);
        writer.Many(facts.ExceptionRegions, region => Write(region, writer));
        writer.Many(facts.Instructions.Where(_selector.Selects).ToImmutableArray(), instruction => _instructions.Write(instruction, writer));
        writer.Optional(facts.MissingMember, member =>
        {
            writer.Int((int)member.Kind);
            writer.String(member.Member);
            writer.String(member.Method);
            writer.Int(member.IlOffset);
            writer.String(member.Message);
            writer.String(member.Assembly);
        });
        writer.Optional(facts.GenericRecursion, cut =>
        {
            writer.String(cut.Method);
            writer.String(cut.Message);
        });
        writer.Optional(facts.UndefinedAccessor, accessor =>
        {
            writer.String(accessor.Method);
            writer.String(accessor.Reason);
        });
        writer.Many(facts.AskedAttributes, writer.Type);
        writer.Many(facts.AskedMembers, member =>
        {
            writer.Int((int)member.Kind);
            writer.String(member.Name);
        });
        // The metadata gives any other method's body: the analysis left it as it is written.
        writer.Optional(program.ReducedMethods.Contains(body.Method.CanonicalName) ? body.Settled : null, settled => _bodies.Write(settled, writer));
    }

    private static void Write(CilExceptionRegion region, KeptProgramWriter writer)
    {
        writer.Int((int)region.Kind);
        writer.Int(region.TryOffset);
        writer.Int(region.TryLength);
        writer.Int(region.HandlerOffset);
        writer.Int(region.HandlerLength);
        writer.OptionalEntity(region.CatchType);
        writer.OptionalInt(region.FilterOffset);
        writer.Type(region.CatchTypeIdentity);
        writer.OptionalInt(region.PassThroughLocal);
    }
}
