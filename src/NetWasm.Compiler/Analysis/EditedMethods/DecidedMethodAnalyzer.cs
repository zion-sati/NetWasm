// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>
/// Gives a method that compares a Type with typeof the body that a full compile gives it (TypeSwitchFolder), and what the code behind
/// each comparison that stays adds to the program among what the method does.
/// </summary>
internal sealed class DecidedMethodAnalyzer(ISettledMethodAnalyzer inner, IFoldedComparisonFinder folded, ITypeSwitchBodyFolder bodies, IDecidedCodeAnalyzer code) : ISettledMethodAnalyzer
{
    private readonly ISettledMethodAnalyzer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IFoldedComparisonFinder _folded = folded ?? throw new ArgumentNullException(nameof(folded));
    private readonly ITypeSwitchBodyFolder _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IDecidedCodeAnalyzer _code = code ?? throw new ArgumentNullException(nameof(code));

    public SettledMethod Analyze(MethodInstanceModel method, EditedProgram program)
    {
        var settled = _inner.Analyze(method, program);
        if (settled.Analysis.TypeSwitchGroups.IsEmpty) return settled;
        var closed = _folded.Find(settled.Analysis);
        var body = closed.IsEmpty ? settled.Analysis.Body : _bodies.Fold(settled.Analysis.Body, closed);
        return settled with { Analysis = _code.Analyze(method, body.Body) };
    }
}
