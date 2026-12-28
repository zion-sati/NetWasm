// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IAnsweredDeclarationFinder
{
    // What objects of the types answer calls of the virtual methods with, for each method that any of them answers.
    ImmutableArray<AnsweredDeclaration> Find(IReadOnlyCollection<MethodInstanceModel> declarations, IReadOnlyCollection<CliTypeIdentity> types);
}
