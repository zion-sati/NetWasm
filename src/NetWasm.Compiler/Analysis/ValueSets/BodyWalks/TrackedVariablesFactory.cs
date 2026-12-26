// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A body's locals and arguments of a followed type whose address it does not take.
internal sealed class TrackedVariablesFactory(IFollowedTypeReader types, IArgumentTypeReader arguments, int allowance) : ITrackedVariablesFactory
{
    private readonly IFollowedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public TrackedVariables Create(ManagedMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var addressed = body.Body.Instructions.Where(static instruction =>
                instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(TrackedVariable.Of).ToHashSet();
        var followed = new Dictionary<TrackedVariable, CliTypeIdentity>();
        for (var local = 0; local < body.Body.LocalSignatureTypes.Length; local++)
            Add(TrackedVariable.Local(local), body.Body.LocalSignatureTypes[local]);
        for (var argument = 0; argument < body.Method.ArgumentCount; argument++)
            Add(TrackedVariable.Argument(argument), _arguments.Read(body.Method, argument));
        return new(body.ControlFlow.Graph, body.Method.CanonicalName, followed, allowance);

        void Add(TrackedVariable variable, CliTypeIdentity? type)
        {
            if (type is not null && !addressed.Contains(variable) && _types.Read(type) != FollowedType.No) followed.Add(variable, type);
        }
    }
}
