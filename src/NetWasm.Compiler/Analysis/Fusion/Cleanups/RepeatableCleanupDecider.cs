// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// A cleanup says in a field that it has run before it runs anything else, and tests that field first.
internal sealed class RepeatableCleanupDecider(
    IExactArgumentBodyReader bodies, IAccessedFieldReader fields, ICleanupExitReader exits, IIdleCleanupDecider idle) : IRepeatableCleanupDecider
{
    private readonly IExactArgumentBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ICleanupExitReader _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly IIdleCleanupDecider _idle = idle ?? throw new ArgumentNullException(nameof(idle));

    public bool IsRepeatable(MethodInstanceModel method, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(type);
        return _bodies.Read(method, 0, type) is { } body && body.Instructions
            .Where(static instruction => instruction.Operation == CilOperation.LoadField)
            .Select(_fields.Read).Where(static field => field.Type.CanonicalName == "primitive:i4").Select(static field => field.Field).Distinct()
            .Any(field => _exits.Read(method, type, field) is { } values &&
                values.All(value => value is { } known && _idle.IsIdle(method, type, new(field, known))));
    }
}
