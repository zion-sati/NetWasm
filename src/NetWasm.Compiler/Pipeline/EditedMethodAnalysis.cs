// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Pipeline;

/// <summary>What analyzes an edit's methods, and what tells which virtual methods a type answers, over the same facts of the program.</summary>
internal sealed class EditedMethodAnalysis(IEditedMethodAnalyzer methods, IAnsweredDeclarationFinder answers)
{
    public IEditedMethodAnalyzer Methods { get; } = methods ?? throw new ArgumentNullException(nameof(methods));

    public IAnsweredDeclarationFinder Answers { get; } = answers ?? throw new ArgumentNullException(nameof(answers));
}
