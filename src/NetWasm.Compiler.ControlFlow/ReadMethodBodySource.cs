// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

/// <summary>A body this compile read. Two are equal when their control flow is.</summary>
internal sealed class ReadMethodBodySource(ValidatedControlFlowGraph controlFlow) : IMethodBodySource, IEquatable<ReadMethodBodySource>
{
    private MethodBodyFacts? _facts;

    public ValidatedControlFlowGraph ControlFlow { get; } = controlFlow;

    // Read once; workers that read at the same time read the same.
    public MethodBodyFacts Facts => _facts ??= MethodBodyFacts.Of(ControlFlow.Graph.MethodBody);

    public CilMethodBody Settled => ControlFlow.Graph.MethodBody;

    public bool WasRead => true;

    public bool Equals(ReadMethodBodySource? other) => other is not null && ControlFlow.Equals(other.ControlFlow);

    public override bool Equals(object? obj) => Equals(obj as ReadMethodBodySource);

    public override int GetHashCode() => ControlFlow.GetHashCode();
}
