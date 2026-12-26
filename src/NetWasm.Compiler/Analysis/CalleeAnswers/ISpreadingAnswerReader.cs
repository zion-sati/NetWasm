// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.CalleeAnswers;

internal interface ISpreadingAnswerReader<TQuestion>
    where TQuestion : IEquatable<TQuestion>
{
    // Whether the answer to the question, or to any question it passes on to, however far, is yes.
    bool Read(TQuestion question);
}
