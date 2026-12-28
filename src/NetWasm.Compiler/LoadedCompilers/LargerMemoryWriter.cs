// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Leaves only a larger size than the one that is there, if that still counts: a process that has just started holds little yet.</summary>
internal sealed class LargerMemoryWriter(ILastMemoryWriter writer, ILastMemoryReader last, ILastMemoryChecker numbers, Func<long> held) : ILastMemoryWriter
{
    private readonly ILastMemoryWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly ILastMemoryReader _last = last ?? throw new ArgumentNullException(nameof(last));
    private readonly ILastMemoryChecker _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly Func<long> _held = held ?? throw new ArgumentNullException(nameof(held));

    public void Write(string notePath)
    {
        if (_last.Read(notePath) is { } before && before.Held >= _held() && _numbers.Check(before)) return;
        _writer.Write(notePath);
    }
}
