// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace System.Runtime.InteropServices.WebAssembly
{
    // A stream to send as a stream<u8>, whose owner is told once nothing reads it any more. The host's word that it has
    // what the stream belongs to can come while the stream is still being copied, so it says nothing about this.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class WitSentStream : Stream
    {
        private readonly Stream _source;
        private readonly Action<Exception?> _ended;

        // Ended is called once: with null at the source's end or when the reader left, or with what reading the source threw.
        public WitSentStream(Stream source, Action<Exception?> ended)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _ended = ended ?? throw new ArgumentNullException(nameof(ended));
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => _source.Read(buffer, offset, count);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            _source.ReadAsync(buffer, offset, count, cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            _source.ReadAsync(buffer, cancellationToken);

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        internal void End(Exception? failure) => _ended(failure);
    }
}
