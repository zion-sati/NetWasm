// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

public sealed record ManagedMethodBody
{
    private readonly IMethodBodySource _source;

    public ManagedMethodBody(
        MethodInstanceModel method,
        ValidatedControlFlowGraph controlFlow)
        : this(method, new ReadMethodBodySource(controlFlow ?? throw new ArgumentNullException(nameof(controlFlow))))
    {
        var body = controlFlow.Graph.MethodBody;
        if (body.Method.Key != method.Definition.Key ||
            body.MethodInstance?.CanonicalName != method.CanonicalName)
        {
            throw new ArgumentException(
                "Validated control flow does not belong to the supplied method instance.",
                nameof(controlFlow));
        }
    }

    private ManagedMethodBody(MethodInstanceModel method, IMethodBodySource source)
    {
        Method = method ?? throw new ArgumentNullException(nameof(method));
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    /// <summary>A method whose body is read from the source when something asks for it.</summary>
    internal static ManagedMethodBody From(MethodInstanceModel method, IMethodBodySource source) => new(method, source);

    public MethodInstanceModel Method { get; }

    public ValidatedControlFlowGraph ControlFlow => _source.ControlFlow;

    public CilMethodBody Body => ControlFlow.Graph.MethodBody;

    /// <summary>The body for keeping it: where the last compile kept it, without the proofs, which reading it here does not make.</summary>
    public CilMethodBody Settled => _source.Settled;

    /// <summary>Whether this compile read the body, rather than the last one kept what it found.</summary>
    public bool WasRead => _source.WasRead;

    /// <summary>What the stages after the analysis read of the whole program's bodies, which needs no body here.</summary>
    public MethodBodyFacts Facts => _source.Facts;
}
