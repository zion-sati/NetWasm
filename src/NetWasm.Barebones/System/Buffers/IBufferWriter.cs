// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Buffers
{
    // .NET's, without GetMemory: this library has no Memory<T>.
    public interface IBufferWriter<T>
    {
        void Advance(int count);

        Span<T> GetSpan(int sizeHint = 0);
    }
}
