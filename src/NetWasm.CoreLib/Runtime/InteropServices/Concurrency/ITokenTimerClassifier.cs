// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Concurrency;

internal interface ITokenTimerClassifier
{
    // Whether a delay's continuation is the timer of a CancellationTokenSource.
    bool CancelsToken(Action continuation);
}
