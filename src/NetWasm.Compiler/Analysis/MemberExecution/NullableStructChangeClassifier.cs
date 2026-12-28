// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;

namespace NetWasm.Compiler.Analysis.MemberExecution;

// Whether a member may change the struct in a nullable: only Object's methods run on it there. A nullable's own members
// change nothing, and the struct's are called on what Value or a conversion copied out.
internal sealed class NullableStructChangeClassifier(IStructChangeClassifier changes) : IStructChangeClassifier
{
    private readonly IStructChangeClassifier _changes = changes ?? throw new ArgumentNullException(nameof(changes));

    public bool MayChange(MemberExecutionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return _changes.MayChange(plan with
        {
            Methods = plan.Methods.Where(static method => method.Value.Callee.DeclaringType.CanonicalName == "primitive:object")
                .ToImmutableDictionary(),
            Fields = ImmutableDictionary<string, FieldInstanceModel>.Empty,
        });
    }
}
