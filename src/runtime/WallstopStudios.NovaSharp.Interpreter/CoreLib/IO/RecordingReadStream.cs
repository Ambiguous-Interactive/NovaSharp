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

            int byteCount = FindConsumedByteCount(
                encoding,
                _data,
                _start,
                _end - _start,
                consumedCharacters,
                out long charactersRemoved
            );
            _start += byteCount;
            _streamOffset += byteCount;
            return charactersRemoved;
        }

        /// <summary>
        /// Finds the byte prefix of <paramref name="bytes"/> that yields
        /// <paramref name="consumedCharacters"/> decoded characters while leaving the rest of the
        /// input decodable to the identical remainder text.
        /// </summary>
        internal static int FindConsumedByteCount(
            Encoding encoding,
            byte[] bytes,
            int offset,
            int count,
            long consumedCharacters,
            out long charactersRemoved
        )
        {
            if (count <= 0 || consumedCharacters <= 0)
            {
                charactersRemoved = 0;
                return 0;
            }

            const int boundarySearchWindow = 16;

            string fullText = encoding.GetString(bytes, offset, count);
            int consumed = (int)Math.Min(consumedCharacters, fullText.Length);
            if (consumed <= 0)
            {
                charactersRemoved = 0;
                return 0;
            }

            if (consumed >= fullText.Length)
            {
                charactersRemoved = consumed;
                return count;
            }

            string remainingText = fullText.Substring(consumed);
            int remainingBytes = encoding.GetByteCount(remainingText);
            int candidate = count - remainingBytes;
            if (
                candidate >= 0
                && candidate <= count
                && SuffixMatches(encoding, bytes, offset, count, candidate, remainingText)
            )
            {
                charactersRemoved = consumed;
                return candidate;
            }

            int hint = FindBoundaryHint(encoding, bytes, offset, count, consumed);
            int searchStart = Math.Max(0, hint - boundarySearchWindow);
            int searchEnd = Math.Min(count, hint + boundarySearchWindow);
            for (int skip = searchStart; skip <= searchEnd; skip++)
            {
                if (SuffixMatches(encoding, bytes, offset, count, skip, remainingText))
                {
                    charactersRemoved = consumed;
                    return skip;
                }
            }

            // Built-in encodings always have a matching boundary within the hint window; retain
            // this fallback for custom encodings.
            for (int skip = 0; skip <= count; skip++)
            {
                if (SuffixMatches(encoding, bytes, offset, count, skip, remainingText))
                {
                    charactersRemoved = consumed;
                    return skip;
                }
            }

            charactersRemoved = consumed;
            return candidate < 0 ? 0 : Math.Min(candidate, count);
        }

        private static int FindBoundaryHint(
            Encoding encoding,
            byte[] bytes,
            int offset,
            int count,
            int consumedCharacters
        )
        {
            Decoder decoder = encoding.GetDecoder();
            char[] characters = new char[Math.Max(4, encoding.GetMaxCharCount(1))];
            long charactersSeen = 0;
            for (int index = 0; index < count; index++)
            {
                int produced = decoder.GetChars(
                    bytes,
                    offset + index,
                    1,
                    characters,
                    0,
                    flush: false
                );
                charactersSeen += produced;
                if (charactersSeen >= consumedCharacters)
                {
                    return index;
                }
            }

            return count;
        }

        private static bool SuffixMatches(
            Encoding encoding,
            byte[] bytes,
            int offset,
            int count,
            int skip,
            string expected
        )
        {
            return string.Equals(
                encoding.GetString(bytes, offset + skip, count - skip),
                expected,
                StringComparison.Ordinal
            );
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
