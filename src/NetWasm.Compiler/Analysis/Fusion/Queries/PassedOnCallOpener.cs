// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// Calls that pass on what another call makes, with the calls they pass on, down to the ones that make the objects.
internal sealed class PassedOnCallOpener(ICallOpener opener, IObjectFactoryCallFinder factories) : ICallOpener
{
    private readonly ICallOpener _opener = opener ?? throw new ArgumentNullException(nameof(opener));
    private readonly IObjectFactoryCallFinder _factories = factories ?? throw new ArgumentNullException(nameof(factories));

    // Methods that return each other's results never reach an object.
    internal const int MaximumLevels = 8;

    public CilMethodBody? Open(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(calls);
        var lines = body.Instructions.Where(instruction => calls.Contains(instruction.Offset)).Select(static instruction => instruction.LineOffset).ToHashSet();
        var opened = _opener.Open(method, body, calls);
        for (var level = 1; opened is not null && level < MaximumLevels; level++)
        {
            var made = _factories.Find(opened).SelectMany(static group => group).ToHashSet();
            ImmutableHashSet<int> passed =
            [
                .. opened.Instructions.Where(instruction => made.Contains(instruction.Offset) && lines.Contains(instruction.LineOffset))
                    .Select(static instruction => instruction.Offset),
            ];
            if (passed.IsEmpty || _opener.Open(method, opened, passed) is not { } deeper) break;
            opened = deeper;
        }
        return opened;
    }
}
