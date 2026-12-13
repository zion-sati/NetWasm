// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Tests.TestSupport;

// Native frames given per exception; an exception not given has none.
internal sealed class FakeNativeFrameReader(Dictionary<Exception, NativeFrame[]> frames) : INativeFrameReader
{
    private readonly Dictionary<Exception, NativeFrame[]> _frames = frames;

    public IReadOnlyList<NativeFrame> Read(Exception exception) => _frames.GetValueOrDefault(exception) ?? [];
}
