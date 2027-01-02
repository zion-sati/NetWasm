// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline;

internal interface IEditedMethodAnalyzer
{
    // Each instantiation, and each other definition's own instance, analyzed alone, as whole-program analysis
    // analyses it when no analysis crosses methods (O0's defaults), with its sites resolved
    // against the types the program allocates. The definitions of
    // generic methods and of methods of generic types have no instance of their own and are left unanalyzed.
    EditedMethods Analyze(IReadOnlyCollection<WrittenMethod> written, EditedProgram program);
}
