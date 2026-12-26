// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal sealed class CalleeKeptAddressReader(ISpreadingAnswerReader<PassedAddress> answers) : ICalleeKeptAddressReader
{
    private readonly ISpreadingAnswerReader<PassedAddress> _answers = answers ?? throw new ArgumentNullException(nameof(answers));

    public bool Keeps(MethodInstanceModel callee, int argument)
    {
        ArgumentNullException.ThrowIfNull(callee);
        return _answers.Read(new(callee, argument));
    }
}
