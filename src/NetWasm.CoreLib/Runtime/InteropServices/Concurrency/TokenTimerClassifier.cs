// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Threading;

namespace System.Runtime.InteropServices.Concurrency;

internal sealed class TokenTimerClassifier : ITokenTimerClassifier
{
    public bool CancelsToken(Action continuation) =>
        continuation.Target is PlatformTimer timer && timer.Runs(CancellationTokenSource.s_timerCallback);
}
