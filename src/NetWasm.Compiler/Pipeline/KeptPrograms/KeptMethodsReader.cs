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

/// <summary>Reads the program's methods in its own order, each without its body: with what later stages read of every body.</summary>
internal sealed class KeptMethodsReader(IKeptMethodAnalyzer analyzer, IKeptInstructionReader instructions, IKeptBodyReader bodies) : IKeptProgramPartReader
{
    private readonly IKeptMethodAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IKeptInstructionReader _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly IKeptBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public ReachableProgram Read(ReachableProgram program, KeptProgramReader reader)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(reader);
        return program with
        {
            Methods = ProgramCollections.Adopt(new Dictionary<EntityKey, ManagedMethodBody>(
                reader.Many(() => KeyValuePair.Create(reader.Entity(), ReadBody(reader))))),
            ConstructedMethods = reader.Entries(() => ReadBody(reader), static body => body.Method.CanonicalName),
            MethodInstances = reader.Entries(reader.Method, static method => method.CanonicalName),
        };
    }

    private ManagedMethodBody ReadBody(KeptProgramReader reader)
    {
        var method = reader.Method();
        var locals = reader.Many(reader.Type);
        var regions = reader.Many(() => ReadRegion(reader));
        var facts = new MethodBodyFacts(reader.Many(() => _instructions.Read(reader)), locals, regions)
        {
            MissingMember = reader.Optional(() => new MissingMemberReference((MissingMemberKind)reader.Int(), reader.String(), reader.String(), reader.Int(), reader.String())
            {
                Assembly = reader.OptionalString(),
            }),
            GenericRecursion = reader.Optional(() => new GenericRecursionCut(reader.String(), reader.String())),
            UndefinedAccessor = reader.Optional(() => new UndefinedUnsafeAccessor(reader.String(), reader.String())),
            AskedAttributes = reader.Many(reader.Type),
            AskedMembers = reader.Many(() => new AskedMember((MemberLookupKind)reader.Int(), reader.OptionalString())),
        };
        return ManagedMethodBody.From(method, new KeptMethodBodySource(method, facts, reader.Optional(() => _bodies.Read(method, facts, reader)), _analyzer));
    }

    private static CilExceptionRegion ReadRegion(KeptProgramReader reader) => new((CilExceptionRegionKind)reader.Int(),
        reader.Int(), reader.Int(), reader.Int(), reader.Int(), reader.OptionalEntity(), reader.OptionalInt())
    {
        CatchTypeIdentity = reader.OptionalType(),
        PassThroughLocal = reader.OptionalInt(),
    };
}
