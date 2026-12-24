// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class ConstructorEscapeRecorder(IUnsetFieldFailer unsetFields) : IConstructorEscapeRecorder
{
    private readonly IUnsetFieldFailer _unsetFields = unsetFields ?? throw new ArgumentNullException(nameof(unsetFields));

    public void Record(ConstructorBlockState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Failures is not null) state.Escaped = true;
        _unsetFields.Fail(state);
    }
}
