// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal sealed class ElementwiseLaneSupportDecider : IElementwiseLaneSupportDecider
{
    public bool Decide(ElementwiseNode node, CliValueKind kind)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Supported(node, kind);
    }

    private static bool Supported(ElementwiseNode node, CliValueKind kind) => node switch
    {
        Linear => kind == CliValueKind.I4,
        Invariant invariant => invariant.Kind is var value && (value == kind || value == CliValueKind.Unknown),
        Element element => Lane(element.Type) == kind,
        Unary unary => (kind is CliValueKind.I4 or CliValueKind.I8 || unary.Operation == CilOperation.Negate) &&
            Supported(unary.Operand, kind),
        Binary binary => (kind is CliValueKind.I4 or CliValueKind.I8
                ? binary.Operation != CilOperation.Divide
                : binary.Operation is CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.Divide) &&
            Supported(binary.Left, kind) && Supported(binary.Right, kind),
        // The remaining node shifts a value.
        _ => kind is CliValueKind.I4 or CliValueKind.I8 && Supported(((Shift)node).Value, kind),
    };
}
