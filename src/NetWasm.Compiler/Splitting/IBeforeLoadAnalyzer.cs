// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Splitting;

internal interface IBeforeLoadAnalyzer
{
    // What the program can run before the piece with these lambdas loads. `unknown` is LazyModuleHost.Unknown.
    MethodsBeforeLoad Analyze(MetadataCompilationSnapshot metadata, CompilationPreparation preparation, SettledProgram program,
        IReadOnlySet<EntityKey> lambdas, MethodInstanceModel unknown);
}
