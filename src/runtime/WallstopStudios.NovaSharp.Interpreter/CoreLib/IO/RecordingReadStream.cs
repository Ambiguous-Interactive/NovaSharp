namespace WallstopStudios.NovaSharp.Interpreter.CoreLib.IO
{
    using System;
    using System.IO;
    using System.Text;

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

        /// <summary>
        /// Gets the number of raw bytes currently retained in the read-ahead buffer.
        /// </summary>
        internal int RetainedLength => _end - _start;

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
                if (_end == _data.Length)
                {
                    CompactOrGrow(1);
                }

                _data[_end++] = (byte)value;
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
        /// Decodes retained bytes from the current boundary and drops the raw bytes that produced
        /// exactly <paramref name="consumedCharacters"/> UTF-16 characters, returning the count
        /// actually discarded.
        /// </summary>
        internal long DiscardConsumedCharacters(Encoding encoding, long consumedCharacters)
        {
            if (consumedCharacters <= 0 || _start >= _end)
            {
                return 0;
            }

            Decoder decoder = encoding.GetDecoder();
            char[] chars = new char[4];
            int index = _start;
            long charactersSeen = 0;
            while (index < _end && charactersSeen < consumedCharacters)
            {
                int byteIndex = index;
                int produced = decoder.GetChars(_data, index, 1, chars, 0, flush: false);
                index++;
                charactersSeen += produced;
                if (charactersSeen > consumedCharacters)
                {
                    // Keep the byte that also produced an unconsumed character so the remainder
                    // can be decoded independently without dropping that character.
                    index = byteIndex;
                    charactersSeen = consumedCharacters;
                    break;
                }
            }

            int dropped = index - _start;
            _start = index;
            _streamOffset += dropped;
            return charactersSeen;
        }

        /// <summary>
        /// Drains the remaining underlying stream into a seekable in-memory stream containing the
        /// raw bytes not yet consumed by the buffered reader and releases the retained buffer.
        /// </summary>
        internal MemoryStream CreateRemainingStream()
        {
            int retained = _end - _start;
            MemoryStream remaining = new(retained + 64);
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
            if (_end + count > _data.Length)
            {
                CompactOrGrow(count);
            }

            Buffer.BlockCopy(source, offset, _data, _end, count);
            _end += count;
        }

        private void CompactOrGrow(int incomingCount)
        {
            int retained = _end - _start;
            if (_start > 0)
            {
                if (retained > 0)
                {
                    Buffer.BlockCopy(_data, _start, _data, 0, retained);
                }

                _start = 0;
                _end = retained;
            }

            if (_end + incomingCount > _data.Length)
            {
                int capacity = Math.Max(_data.Length, 256);
                while (capacity < _end + incomingCount)
                {
                    capacity *= 2;
                }

                byte[] grown = new byte[capacity];
                if (_end > 0)
                {
                    Buffer.BlockCopy(_data, 0, grown, 0, _end);
                }

                _data = grown;
            }
        }
    }
}
