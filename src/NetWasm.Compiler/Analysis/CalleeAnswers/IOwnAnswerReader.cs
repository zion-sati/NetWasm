// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.CalleeAnswers;

internal interface IOwnAnswerReader<TQuestion>
    where TQuestion : IEquatable<TQuestion>
{
    // Null when the answer is yes whatever else is asked; otherwise the questions of which any yes makes it yes.
    ImmutableArray<TQuestion>? Read(TQuestion question);
}
