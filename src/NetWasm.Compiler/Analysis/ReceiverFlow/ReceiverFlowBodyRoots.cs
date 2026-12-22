// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The roots a program's bodies give the receiver flow, each body read once: a settle reads the
// bodies added since the last one, and again only a body whose resumption stub or lowered body was not defined yet.
// Reading every body at each settle was 6.4 s of the issue-253 SampleApp's 194 s compile on the M1, in the settles of
// its first two closures. The engine takes each method once (Boundary, Reach), so leaving out a root it was given
// before changes nothing, and the new roots come in the order reading every body gives them: an earlier body's first.
internal sealed class ReceiverFlowBodyRoots(IReadOnlyDictionary<EntityKey, ManagedMethodBody> definitions)
{
    private readonly IReadOnlyDictionary<EntityKey, ManagedMethodBody> _definitions =
        definitions ?? throw new ArgumentNullException(nameof(definitions));
    private List<ManagedMethodBody> _awaiting = [];
    private int _generatedRead;
    private int _constructorsRead;

    // The generated code the bodies stand for: of the bodies still awaiting a
    // definition, then of those not read before. Bodies only grow at their end, so that is the bodies' order.
    internal List<MethodInstanceModel> Generated(IReadOnlyList<ManagedMethodBody> bodies)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        var roots = new List<MethodInstanceModel>();
        var awaiting = _awaiting;
        _awaiting = [];
        foreach (var body in awaiting) Read(body, roots);
        for (; _generatedRead < bodies.Count; _generatedRead++) Read(bodies[_generatedRead], roots);
        return roots;
    }

    // The static constructors among the bodies not read before, which the runtime runs.
    internal List<MethodInstanceModel> StaticConstructors(IReadOnlyList<ManagedMethodBody> bodies)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        var roots = new List<MethodInstanceModel>();
        for (; _constructorsRead < bodies.Count; _constructorsRead++)
        {
            var method = bodies[_constructorsRead].Method;
            if (method.Definition is { Name: ".cctor", IsStatic: true }) roots.Add(method);
        }
        return roots;
    }

    // A body gives itself where it is a runtime-async method's lowered body or an async iterator's Dispose, and its
    // method's resumption stub and lowered body, those the definitions hold; it is read again until they hold both.
    private void Read(ManagedMethodBody body, List<MethodInstanceModel> roots)
    {
        var definition = body.Method.Definition;
        if (definition.RuntimeAsyncBodyOf is not null || definition.AsyncIteratorDisposeOf is not null) roots.Add(body.Method);
        var awaits = false;
        foreach (var generated in (ReadOnlySpan<EntityKey?>)[definition.RuntimeAsyncResumer, definition.RuntimeAsyncBody])
        {
            if (generated is not { } key) continue;
            if (_definitions.TryGetValue(key, out var made)) roots.Add(made.Method);
            else awaits = true;
        }
        if (awaits) _awaiting.Add(body);
    }
}
