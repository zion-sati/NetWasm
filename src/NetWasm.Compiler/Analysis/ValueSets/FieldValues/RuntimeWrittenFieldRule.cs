// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.ReceiverFlow;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// The runtime writes it.
internal sealed class RuntimeWrittenFieldRule(IRuntimeWrittenFields written) : IUnseenFieldValueRule
{
    private readonly IRuntimeWrittenFields _written = written ?? throw new ArgumentNullException(nameof(written));

    public string? Explain(ValueField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return _written.IsWritten(field.Definition) ? "a field the runtime writes" : null;
    }
}
