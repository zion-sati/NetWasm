// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

// Where the compile cut a generic recursion off, the body it emits is the cut's and no method's own: an analysis meets
// the recursion at the same method and cuts it off again, so it starts from the bodies of the others.
internal sealed class SettledProgramReader : ISettledProgramReader
{
    public SettledProgram Read(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName, StringComparer.Ordinal)
            .Where(body => body.Body.GenericRecursion is null)
            .ToArray();
        return new(
            bodies.ToImmutableDictionary(body => body.Method.CanonicalName, body => body.Body, StringComparer.Ordinal),
            bodies.ToLookup(body => body.Method.Definition.Key, body => body.Method));
    }
}
