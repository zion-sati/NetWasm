// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>A method the last compile kept without its body, which is read again only when something needs it.</summary>
internal sealed class KeptMethodBodySource(MethodInstanceModel method, MethodBodyFacts facts, CilMethodBody? rewritten, IKeptMethodAnalyzer analyzer) : IMethodBodySource
{
    private readonly MethodInstanceModel _method = method ?? throw new ArgumentNullException(nameof(method));
    private readonly IKeptMethodAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private ValidatedControlFlowGraph? _controlFlow;

    // Read once; workers that read at the same time read the same.
    public ValidatedControlFlowGraph ControlFlow => _controlFlow ??= _analyzer.Analyze(_method, rewritten);

    public MethodBodyFacts Facts { get; } = facts ?? throw new ArgumentNullException(nameof(facts));

    public CilMethodBody Settled => rewritten ?? ControlFlow.Graph.MethodBody;

    public bool WasRead => _controlFlow is not null;
}
