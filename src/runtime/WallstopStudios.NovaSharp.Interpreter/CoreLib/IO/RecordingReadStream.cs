namespace WallstopStudios.NovaSharp.Interpreter.CoreLib.IO
{
    using System;
    using System.IO;

    /// <summary>
    /// Wraps a non-seekable input stream and retains raw bytes read ahead so buffered text
    /// readers can hand the exact remaining bytes to host loaders such as <c>loadfile</c>.
    /// </summary>
    internal sealed class RecordingReadStream : Stream
    {
        private readonly Stream _inner;
        private byte[] _data = new byte[256];
        private int _count;
        private long _baseOffset;

        /// <summary>
        /// Initializes a recording wrapper around a non-seekable input stream.
        /// </summary>
        /// <param name="inner">Stream to read and record from.</param>
        internal RecordingReadStream(Stream inner)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        /// <inheritdoc />
        public override bool CanRead => _inner.CanRead;

        /// <inheritdoc />
        public override bool CanSeek => false;

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override long Length => throw new NotSupportedException();

        /// <inheritdoc />
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override void Flush() { }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = _inner.Read(buffer, offset, count);
            if (read > 0)
            {
                Append(buffer, offset, read);
            }

            return read;
        }

        /// <inheritdoc />
        public override int ReadByte()
        {
            int value = _inner.ReadByte();
            if (value >= 0)
            {
                byte single = (byte)value;
                Append(new[] { single }, 0, 1);
            }

            return value;
        }

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Determines whether the retained bytes still starting at stream offset zero begin with
        /// the supplied encoding preamble.
        /// </summary>
        internal bool StartsWith(byte[] prefix)
        {
            if (_baseOffset != 0 || prefix == null || prefix.Length == 0 || _count < prefix.Length)
            {
                return false;
            }

            for (int i = 0; i < prefix.Length; i++)
            {
                if (_data[i] != prefix[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Drops retained bytes whose stream offsets are below the consumed raw-byte offset.
        /// </summary>
        internal void DiscardConsumedPrefix(long consumedBytes)
        {
            if (consumedBytes <= _baseOffset)
            {
                return;
            }

            long dropLong = consumedBytes - _baseOffset;
            if (dropLong >= _count)
            {
                _baseOffset += _count;
                _count = 0;
                return;
            }

            int drop = (int)dropLong;
            int remaining = _count - drop;
            Buffer.BlockCopy(_data, drop, _data, 0, remaining);
            _count = remaining;
            _baseOffset += drop;
        }

        /// <summary>
        /// Drains the remaining underlying stream into a seekable in-memory stream containing
        /// the raw bytes not yet consumed by the buffered reader, and releases retained bytes.
        /// </summary>
        internal Stream CreateRemainingStream()
        {
            byte[] chunk = new byte[4096];
            while (true)
            {
                int read = _inner.Read(chunk, 0, chunk.Length);
                if (read <= 0)
                {
                    break;
                }

                Append(chunk, 0, read);
            }

            byte[] remaining = new byte[_count];
            if (_count > 0)
            {
                Buffer.BlockCopy(_data, 0, remaining, 0, _count);
            }

            _baseOffset += _count;
            _count = 0;
            return new MemoryStream(remaining, writable: false);
        }

        private void Append(byte[] source, int offset, int count)
        {
            int required = _count + count;
            if (required > _data.Length)
            {
                int capacity = _data.Length;
                while (capacity < required)
                {
                    capacity *= 2;
                }

                byte[] grown = new byte[capacity];
                Buffer.BlockCopy(_data, 0, grown, 0, _count);
                _data = grown;
            }

            Buffer.BlockCopy(source, offset, _data, _count, count);
            _count = required;
        }
    }
}
