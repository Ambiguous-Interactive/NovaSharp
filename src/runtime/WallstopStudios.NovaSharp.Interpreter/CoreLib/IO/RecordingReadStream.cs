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
        private int _start;
        private int _end;
        private long _streamOffset;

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
            // The wrapper never owns the host stream; engines must not dispose StandardInput.
            base.Dispose(disposing);
        }

        /// <summary>
        /// Determines whether the retained bytes still starting at stream offset zero begin with
        /// the supplied encoding preamble.
        /// </summary>
        internal bool StartsWith(byte[] prefix)
        {
            if (
                _streamOffset != 0
                || prefix == null
                || prefix.Length == 0
                || _end - _start < prefix.Length
            )
            {
                return false;
            }

            for (int i = 0; i < prefix.Length; i++)
            {
                if (_data[_start + i] != prefix[i])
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
            if (consumedBytes <= _streamOffset)
            {
                return;
            }

            long dropLong = consumedBytes - _streamOffset;
            int available = _end - _start;
            if (dropLong >= available)
            {
                _streamOffset += available;
                _start = 0;
                _end = 0;
                return;
            }

            int drop = (int)dropLong;
            _start += drop;
            _streamOffset += drop;
        }

        /// <summary>
        /// Drains the remaining underlying stream into a seekable in-memory stream containing the
        /// raw bytes not yet consumed by the buffered reader, optionally re-prepending an encoding
        /// preamble, and releases the retained buffer.
        /// </summary>
        internal Stream CreateRemainingStream(byte[] prefix)
        {
            int prefixLength = prefix?.Length ?? 0;
            MemoryStream remaining = new(prefixLength + (_end - _start) + 64);
            if (prefixLength > 0)
            {
                remaining.Write(prefix, 0, prefixLength);
            }

            int retained = _end - _start;
            if (retained > 0)
            {
                remaining.Write(_data, _start, retained);
            }

            byte[] chunk = new byte[4096];
            while (true)
            {
                int read = _inner.Read(chunk, 0, chunk.Length);
                if (read <= 0)
                {
                    break;
                }

                remaining.Write(chunk, 0, read);
            }

            _streamOffset += retained;
            _start = 0;
            _end = 0;
            _data = Array.Empty<byte>();
            remaining.Position = 0;
            return remaining;
        }

        private void Append(byte[] source, int offset, int count)
        {
            int retained = _end - _start;
            if (retained + count > _data.Length)
            {
                int capacity = _data.Length;
                while (capacity < retained + count)
                {
                    capacity *= 2;
                }

                byte[] grown = new byte[capacity];
                if (retained > 0)
                {
                    Buffer.BlockCopy(_data, _start, grown, 0, retained);
                }

                _data = grown;
                _start = 0;
                _end = retained;
            }
            else if (_start > 0 && _end == _data.Length)
            {
                if (retained > 0)
                {
                    Buffer.BlockCopy(_data, _start, _data, 0, retained);
                }

                _start = 0;
                _end = retained;
            }

            Buffer.BlockCopy(source, offset, _data, _end, count);
            _end += count;
        }
    }
}
