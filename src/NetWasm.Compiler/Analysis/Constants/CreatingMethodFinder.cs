// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class CreatingMethodFinder : ICreatingMethodFinder
{
    public IEnumerable<CreatingMethod> Find(IReadOnlyList<ManagedMethodBody> bodies)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        return bodies.Select(static body => new CreatingMethod(body, Created(body))).Where(static method => !method.Types.IsEmpty);
    }

    private static ImmutableArray<CliTypeIdentity> Created(ManagedMethodBody body) =>
        [.. body.Body.Instructions
            .Where(static instruction => instruction.Operation == CilOperation.NewObject)
            .Select(static instruction => instruction.Operand)
            .OfType<CilOperand.MethodInstance>()
            .Where(static operand => operand.Value.CreatesOnly)
            .Select(static operand => operand.Value.DeclaringType)
            .Distinct()];
}
