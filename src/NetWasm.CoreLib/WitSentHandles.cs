// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.WebAssembly
{
    // The handles among an async call's arguments. They are the callee's once it takes its arguments; until then they are
    // still the caller's, which drops them if the call is cancelled.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class WitSentHandles
    {
        private Handle? _last;

        public void Add(int handle, Action<int> drop) => _last = new Handle(handle, drop, _last);

        internal void Drop()
        {
            for (var sent = _last; sent is not null; sent = sent.Previous)
            {
                sent.Drop(sent.Value);
            }

            _last = null;
        }

        private sealed class Handle(int value, Action<int> drop, Handle? previous)
        {
            internal int Value { get; } = value;

            internal Action<int> Drop { get; } = drop;

            internal Handle? Previous { get; } = previous;
        }
    }
}
