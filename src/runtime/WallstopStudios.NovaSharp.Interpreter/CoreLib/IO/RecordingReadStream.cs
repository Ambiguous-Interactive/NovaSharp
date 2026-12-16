namespace WallstopStudios.NovaSharp.Interpreter.CoreLib.IO
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.IO;
    using System.Text;

    /// <summary>
    /// Wraps a non-seekable input stream and retains raw bytes read ahead so buffered text
    /// readers can hand the exact remaining bytes to host loaders such as <c>loadfile</c>.
    /// </summary>
    internal sealed class RecordingReadStream : Stream
    {
        private Stream _inner;
        private byte[] _data = new byte[256];
        private int _start;
        private int _end;
        private long _streamOffset;
        private byte[] _primeData = Array.Empty<byte>();
        private int _primePosition;
        private int _primeLength;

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
            if (_primePosition < _primeLength)
            {
                int toCopy = Math.Min(count, _primeLength - _primePosition);
                Buffer.BlockCopy(_primeData, _primePosition, buffer, offset, toCopy);
                _primePosition += toCopy;
                Append(buffer, offset, toCopy);
                return toCopy;
            }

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
            if (_primePosition < _primeLength)
            {
                byte primed = _primeData[_primePosition++];
                AppendByte(primed);
                return primed;
            }

            int value = _inner.ReadByte();
            if (value >= 0)
            {
                AppendByte((byte)value);
            }

            return value;
        }

        /// <summary>
        /// Reads just the initial bytes from the host stream to let short-reading non-seekable
        /// streams present a complete BOM to <see cref="StreamReader"/> detection. Primed bytes
        /// are replayed to later reads and recorded then.
        /// </summary>
        internal void PrimeBomPrefix()
        {
            if (_primeLength > 0 || _streamOffset != 0 || _end != _start || _primeData.Length > 0)
            {
                return;
            }

            byte[] prime = new byte[4];
            int count = ReadBomProbePrefix(_inner, prime);
            if (count <= 0)
            {
                return;
            }

            _primeData = prime;
            _primeLength = count;
            _primePosition = 0;
        }

        /// <summary>
        /// Reads only the initial bytes needed to distinguish a supported BOM, stopping as soon
        /// as the bytes read cannot match any preamble.
        /// </summary>
        internal static int ReadBomProbePrefix(Stream stream, byte[] buffer)
        {
            int maxBytes = Math.Min(buffer.Length, 4);
            int count = stream.Read(buffer, 0, maxBytes);
            if (count <= 0)
            {
                return 0;
            }

            int first = buffer[0];
            if (count == 1 && first == 0x00)
            {
                // A lone NUL is already a complete default character. Do not block a live
                // stream for extra bytes just to see whether it could be a UTF-32BE BOM;
                // seekable streams with known remaining bytes can still finish the probe.
                bool hasKnownRemainingBytes = false;
                if (stream.CanSeek)
                {
                    try
                    {
                        hasKnownRemainingBytes = stream.Position < stream.Length;
                    }
                    catch (NotSupportedException) { }
                }

                if (!hasKnownRemainingBytes)
                {
                    return 1;
                }
            }

            if (first == 0xEF)
            {
                if (count == 1 && !TryAppendProbeByte(stream, buffer, ref count))
                {
                    return count;
                }

                if (buffer[1] != 0xBB)
                {
                    return count;
                }

                if (count == 2)
                {
                    TryAppendProbeByte(stream, buffer, ref count);
                }
            }
            else if (first == 0xFF)
            {
                if (count == 1 && !TryAppendProbeByte(stream, buffer, ref count))
                {
                    return count;
                }

                if (buffer[1] != 0xFE)
                {
                    return count;
                }

                if (count == 2 && !TryAppendProbeByte(stream, buffer, ref count))
                {
                    return count;
                }

                if (buffer[2] != 0x00)
                {
                    return count;
                }

                if (count == 3)
                {
                    TryAppendProbeByte(stream, buffer, ref count);
                }
            }
            else if (first == 0xFE)
            {
                if (count == 1)
                {
                    TryAppendProbeByte(stream, buffer, ref count);
                }
            }
            else if (first == 0x00)
            {
                if (count == 1 && !TryAppendProbeByte(stream, buffer, ref count))
                {
                    return count;
                }

                if (buffer[1] != 0x00)
                {
                    return count;
                }

                if (count == 2 && !TryAppendProbeByte(stream, buffer, ref count))
                {
                    return count;
                }

                if (buffer[2] != 0xFE)
                {
                    return count;
                }

                if (count == 3)
                {
                    TryAppendProbeByte(stream, buffer, ref count);
                }
            }

            return count;
        }

        private static bool TryAppendProbeByte(Stream stream, byte[] buffer, ref int count)
        {
            if (count >= buffer.Length)
            {
                return false;
            }

            int next = stream.ReadByte();
            if (next < 0)
            {
                return false;
            }

            buffer[count++] = (byte)next;
            return true;
        }

        /// <summary>
        /// Copies the unread primed prefix bytes without advancing past them.
        /// </summary>
        internal int CopyPrimedBytes(byte[] destination)
        {
            int remaining = _primeLength - _primePosition;
            if (remaining <= 0 || destination == null || destination.Length == 0)
            {
                return 0;
            }

            int toCopy = Math.Min(remaining, destination.Length);
            Buffer.BlockCopy(_primeData, _primePosition, destination, 0, toCopy);
            return toCopy;
        }

        /// <summary>
        /// Drops primed bytes whose stream offsets have been consumed as an encoding preamble.
        /// </summary>
        internal void DiscardPrimedBytes(int count)
        {
            int remaining = _primeLength - _primePosition;
            if (count <= 0 || remaining <= 0)
            {
                return;
            }

            int drop = Math.Min(count, remaining);
            _primePosition += drop;
            _streamOffset += drop;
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
        /// Detaches the retained bytes and underlying stream into a seekable handoff stream so
        /// loaders can inspect and consume a dump without draining the rest of standard input.
        /// </summary>
        internal HandoffStream CreateHandoffStream()
        {
            int retained = _end - _start;
            int primeRemaining = _primeLength - _primePosition;
            byte[] prefix = new byte[retained + primeRemaining];
            if (retained > 0)
            {
                Buffer.BlockCopy(_data, _start, prefix, 0, retained);
            }

            if (primeRemaining > 0)
            {
                Buffer.BlockCopy(_primeData, _primePosition, prefix, retained, primeRemaining);
            }

            HandoffStream handoff = new(_inner, prefix, _streamOffset);
            _start = 0;
            _end = 0;
            _data = Array.Empty<byte>();
            _primeData = Array.Empty<byte>();
            _primePosition = 0;
            _primeLength = 0;
            return handoff;
        }

        /// <summary>
        /// Restores unread bytes from a handoff stream in front of the remaining host stream so
        /// later <c>io.stdin</c> reads continue where the loader stopped.
        /// </summary>
        internal void RestoreFromHandoff(HandoffStream handoff)
        {
            byte[] leftover = handoff.TakeUnreadBytes();
            Stream tail = handoff.Inner;
            if (tail is PrefixedReadStream prefixed)
            {
                byte[] remaining = prefixed.TakeRemainingPrefix();
                if (remaining.Length > 0)
                {
                    if (leftover.Length == 0)
                    {
                        leftover = remaining;
                    }
                    else
                    {
                        byte[] combined = new byte[leftover.Length + remaining.Length];
                        Buffer.BlockCopy(leftover, 0, combined, 0, leftover.Length);
                        Buffer.BlockCopy(remaining, 0, combined, leftover.Length, remaining.Length);
                        leftover = combined;
                    }
                }

                tail = prefixed.Tail;
            }

            _inner = leftover.Length > 0 ? new PrefixedReadStream(leftover, tail) : tail;
            _streamOffset = handoff.BaseOffset + handoff.ConsumedBytes;
            _start = 0;
            _end = 0;
            _data = Array.Empty<byte>();
            _primeData = Array.Empty<byte>();
            _primePosition = 0;
            _primeLength = 0;
        }

        /// <summary>
        /// Seekable, lazily filled view over recorded standard-input bytes and the remaining host
        /// stream. Bytes read for a loader remain available so unread bytes can be handed back.
        /// </summary>
        [SuppressMessage(
            "Usage",
            "CA2213:Disposable fields should be disposed",
            Justification = "HandoffStream borrows the host stream and must never dispose it."
        )]
        internal sealed class HandoffStream : Stream
        {
            private readonly long _baseOffset;
            private readonly Stream _inner;
            private byte[] _buffer;
            private int _position;
            private int _end;
            private int _syntheticPrefixLength;

            internal HandoffStream(Stream inner, byte[] initialBytes, long baseOffset)
            {
                _inner = inner;
                _buffer = initialBytes;
                _end = initialBytes.Length;
                _baseOffset = baseOffset;
            }

            internal long BaseOffset => _baseOffset;

            internal Stream Inner => _inner;

            internal int ConsumedBytes => Math.Max(0, _position - _syntheticPrefixLength);

            /// <summary>
            /// Prepends a detected encoding preamble without changing the underlying stream.
            /// </summary>
            internal void Prepend(byte[] preamble)
            {
                if (preamble == null || preamble.Length == 0)
                {
                    return;
                }

                byte[] combined = new byte[preamble.Length + _end];
                Buffer.BlockCopy(preamble, 0, combined, 0, preamble.Length);
                Buffer.BlockCopy(_buffer, 0, combined, preamble.Length, _end);
                _buffer = combined;
                _end = combined.Length;
                _position = 0;
                _syntheticPrefixLength += preamble.Length;
            }

            /// <summary>
            /// Copies the raw bytes fetched from the underlying stream that the loader did not
            /// consume, excluding any synthetic preamble.
            /// </summary>
            internal byte[] TakeUnreadBytes()
            {
                int start = Math.Max(_position, _syntheticPrefixLength);
                if (start >= _end)
                {
                    return Array.Empty<byte>();
                }

                byte[] leftover = new byte[_end - start];
                Buffer.BlockCopy(_buffer, start, leftover, 0, leftover.Length);
                return leftover;
            }

            public override bool CanRead => true;

            public override bool CanSeek => true;

            public override bool CanWrite => false;

            public override long Length => _end;

            public override long Position
            {
                get => _position;
                set => Seek(value, SeekOrigin.Begin);
            }

            public override void Flush() { }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (buffer == null)
                {
                    throw new ArgumentNullException(nameof(buffer));
                }

                if (offset < 0 || count < 0 || offset + count > buffer.Length)
                {
                    throw new ArgumentOutOfRangeException(nameof(count));
                }

                if (count == 0)
                {
                    return 0;
                }

                if (_position >= _end)
                {
                    EnsureCapacity(_end + count);
                    int fetched = _inner.Read(_buffer, _end, count);
                    if (fetched <= 0)
                    {
                        return 0;
                    }

                    _end += fetched;
                }

                int available = _end - _position;
                int toCopy = Math.Min(count, available);
                Buffer.BlockCopy(_buffer, _position, buffer, offset, toCopy);
                _position += toCopy;
                return toCopy;
            }

            public override int ReadByte()
            {
                if (_position >= _end)
                {
                    int value = _inner.ReadByte();
                    if (value < 0)
                    {
                        return -1;
                    }

                    EnsureCapacity(_end + 1);
                    _buffer[_end++] = (byte)value;
                }

                return _buffer[_position++];
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                long target = origin switch
                {
                    SeekOrigin.Begin => offset,
                    SeekOrigin.Current => _position + offset,
                    SeekOrigin.End => _end + offset,
                    _ => throw new ArgumentOutOfRangeException(nameof(origin)),
                };

                if (target < 0 || target > _end)
                {
                    throw new IOException("Cannot seek outside buffered input.");
                }

                _position = (int)target;
                return _position;
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }

            protected override void Dispose(bool disposing)
            {
                // The host stream belongs to the caller; the handoff view never closes it.
                base.Dispose(disposing);
            }

            private void EnsureCapacity(int required)
            {
                if (required <= _buffer.Length)
                {
                    return;
                }

                int capacity = Math.Max(_buffer.Length, 256);
                while (capacity < required)
                {
                    capacity = capacity <= int.MaxValue / 2 ? capacity * 2 : required;
                }

                byte[] grown = new byte[capacity];
                if (_end > 0)
                {
                    Buffer.BlockCopy(_buffer, 0, grown, 0, _end);
                }

                _buffer = grown;
            }
        }

        [SuppressMessage(
            "Usage",
            "CA2213:Disposable fields should be disposed",
            Justification = "PrefixedReadStream borrows the host stream and must never dispose it."
        )]
        private sealed class PrefixedReadStream : Stream
        {
            private readonly byte[] _prefix;
            private readonly Stream _tail;
            private int _prefixPosition;

            internal PrefixedReadStream(byte[] prefix, Stream tail)
            {
                _prefix = prefix;
                _tail = tail;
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

            public override void Flush() { }

            internal Stream Tail => _tail;

            internal byte[] TakeRemainingPrefix()
            {
                int remaining = _prefix.Length - _prefixPosition;
                if (remaining <= 0)
                {
                    _prefixPosition = _prefix.Length;
                    return Array.Empty<byte>();
                }

                byte[] copy = new byte[remaining];
                Buffer.BlockCopy(_prefix, _prefixPosition, copy, 0, remaining);
                _prefixPosition = _prefix.Length;
                return copy;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_prefixPosition < _prefix.Length)
                {
                    int toCopy = Math.Min(count, _prefix.Length - _prefixPosition);
                    Buffer.BlockCopy(_prefix, _prefixPosition, buffer, offset, toCopy);
                    _prefixPosition += toCopy;
                    return toCopy;
                }

                return _tail.Read(buffer, offset, count);
            }

            public override int ReadByte()
            {
                if (_prefixPosition < _prefix.Length)
                {
                    return _prefix[_prefixPosition++];
                }

                return _tail.ReadByte();
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }

            protected override void Dispose(bool disposing)
            {
                // The wrapped host stream remains owned by RecordingReadStream.
                base.Dispose(disposing);
            }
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

        private void AppendByte(byte value)
        {
            if (_end == _data.Length)
            {
                CompactOrGrow(1);
            }

            _data[_end++] = value;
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
