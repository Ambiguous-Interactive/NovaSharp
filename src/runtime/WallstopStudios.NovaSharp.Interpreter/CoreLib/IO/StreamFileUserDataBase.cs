namespace WallstopStudios.NovaSharp.Interpreter.CoreLib.IO
{
    using System;
    using System.IO;
    using System.Text;
    using Cysharp.Text;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;

    /// <summary>
    /// Abstract class implementing a file Lua userdata. Methods are meant to be called by Lua code.
    /// </summary>
#pragma warning disable CA1001 // Buffers are disposed through Lua's CloseCore lifecycle instead of IDisposable.
    internal abstract class StreamFileUserDataBase : FileUserDataBase
    {
        private static readonly byte[] Utf8Preamble = { 0xEF, 0xBB, 0xBF };
        private static readonly byte[] Utf16LePreamble = { 0xFF, 0xFE };
        private static readonly byte[] Utf16BePreamble = { 0xFE, 0xFF };
        private static readonly byte[] Utf32LePreamble = { 0xFF, 0xFE, 0x00, 0x00 };
        private static readonly byte[] Utf32BePreamble = { 0x00, 0x00, 0xFE, 0xFF };
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false
        );
        private static readonly Encoding Utf16LeNoBom = new UnicodeEncoding(
            bigEndian: false,
            byteOrderMark: false
        );
        private static readonly Encoding Utf16BeNoBom = new UnicodeEncoding(
            bigEndian: true,
            byteOrderMark: false
        );
        private static readonly Encoding Utf32LeNoBom = new UTF32Encoding(
            bigEndian: false,
            byteOrderMark: false
        );
        private static readonly Encoding Utf32BeNoBom = new UTF32Encoding(
            bigEndian: true,
            byteOrderMark: false
        );

        /// <summary>Underlying stream instance backing this userdata.</summary>
        protected Stream _streamInstance;

        /// <summary>Reader used when the file is opened for input.</summary>
        protected StreamReader _streamReaderInstance;

        /// <summary>Writer used when the file is opened for output.</summary>
        protected StreamWriter _streamWriterInstance;

        /// <summary>True when the userdata reads from its stream.</summary>
        protected bool _isInputMode;

        /// <summary>True when the userdata was opened for writing.</summary>
        private bool _canWrite;

        /// <summary>AutoFlush mode applied when a deferred writer is created.</summary>
        private bool _autoFlush = true;

        /// <summary>
        /// Trailing high surrogate held back from an auto-flushed write so the next write can
        /// complete the pair. StreamWriter.Flush() finalizes its encoder, unlike AutoFlush.
        /// </summary>
        private char? _pendingHighSurrogate;

        /// <summary>True when the userdata has been closed.</summary>
        protected bool _isClosed;

        /// <summary>Logical position tracked for buffered readers.</summary>
        protected long _logicalPosition;

        /// <summary>Whether the file was opened in binary mode.</summary>
        protected bool _isBinaryMode;

        /// <summary>Whether there's a pending carriage return from the previous read.</summary>
        protected bool _pendingCarriageReturnOnRead;

        private char? _pendingLowSurrogate;
        private long _consumedInputCharacters;
        private bool _recordingPreambleChecked;
        private bool _preambleDetectionDone;
        private bool _inputEncodingDetectionCompleted;
        private bool _hasInputPreamble;
        private byte[] _detectedInputPreamble;
        private long _inputPreambleStart;
        private long _inputPreambleEnd;
        private Encoding _detectedInputEncoding;
        private RecordingReadStream.HandoffStream _recordingHandoff;

        /// <summary>
        /// Initializes the userdata with the supplied stream, reader, and writer handles.
        /// </summary>
        protected void Initialize(
            Stream stream,
            StreamReader reader,
            StreamWriter writer,
            bool isBinaryMode
        )
        {
            _streamInstance = stream;
            _streamReaderInstance = reader;
            _streamWriterInstance = writer;
            _isInputMode = reader != null;
            _canWrite = writer != null;
            _autoFlush = writer == null || writer.AutoFlush;
            _logicalPosition =
                _streamInstance != null && _streamInstance.CanSeek ? _streamInstance.Position : 0;
            _isBinaryMode = isBinaryMode;
            _pendingCarriageReturnOnRead = false;
        }

        /// <summary>
        /// Initializes the userdata without creating its buffered reader or writer. The wrapper is
        /// created on first use, which keeps the standard handles cheap for scripts that never do
        /// IO while preserving construction-time handle access.
        /// </summary>
        protected void InitializeDeferred(Stream stream, bool isInputMode, bool isBinaryMode)
        {
            if (isInputMode && !stream.CanSeek)
            {
                stream = new RecordingReadStream(stream);
            }

            _streamInstance = stream;
            _streamReaderInstance = null;
            _streamWriterInstance = null;
            _isInputMode = isInputMode;
            _canWrite = !isInputMode;
            _logicalPosition =
                _streamInstance != null && _streamInstance.CanSeek ? _streamInstance.Position : 0;
            _isBinaryMode = isBinaryMode;
            _pendingCarriageReturnOnRead = false;
        }

        private StreamReader GetReader()
        {
            if (_streamReaderInstance == null && _isInputMode)
            {
                bool seekable = _streamInstance != null && _streamInstance.CanSeek;
                if (seekable)
                {
                    EnsureSeekablePreambleDetected();
                }
                else if (
                    !_inputEncodingDetectionCompleted
                    && _streamInstance is RecordingReadStream recording
                )
                {
                    DetectRecordingPreamble(recording);
                }

                bool useStoredEncoding =
                    seekable || _hasInputPreamble || _inputEncodingDetectionCompleted;
                _streamReaderInstance = new StreamReader(
                    _streamInstance,
                    useStoredEncoding ? _detectedInputEncoding ?? Utf8NoBom : Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: !seekable
                        && !_hasInputPreamble
                        && !_inputEncodingDetectionCompleted,
                    bufferSize: 1024,
                    leaveOpen: true
                );

                if (!seekable)
                {
                    _inputEncodingDetectionCompleted = true;
                    _detectedInputEncoding ??= Utf8NoBom;
                }
            }

            return _streamReaderInstance;
        }

        private void DetectRecordingPreamble(RecordingReadStream recording)
        {
            if (_detectedInputPreamble != null)
            {
                return;
            }

            recording.PrimeBomPrefix();
            byte[] probe = new byte[4];
            int probeCount = recording.CopyPrimedBytes(probe);
            byte[] detected = MatchPreamble(probe, probeCount, out Encoding detectedEncoding);
            if (detected == null)
            {
                return;
            }

            _detectedInputPreamble = detected;
            _detectedInputEncoding = detectedEncoding;
            _hasInputPreamble = true;
            _inputPreambleStart = 0;
            _inputPreambleEnd = detected.Length;
            recording.DiscardPrimedBytes(detected.Length);
        }

        private void EnsureSeekablePreambleDetected()
        {
            if (_streamInstance == null || !_streamInstance.CanSeek || _preambleDetectionDone)
            {
                return;
            }

            _preambleDetectionDone = true;
            DetectSeekablePreamble();
        }

        private void DetectSeekablePreamble()
        {
            long originalPosition = _streamInstance.Position;
            byte[] buffer = new byte[4];
            int totalRead;
            try
            {
                totalRead = RecordingReadStream.ReadBomProbePrefix(_streamInstance, buffer);
            }
            finally
            {
                _streamInstance.Position = originalPosition;
            }

            byte[] preamble = MatchPreamble(buffer, totalRead, out Encoding encoding);
            if (preamble != null)
            {
                _detectedInputPreamble = preamble;
                _hasInputPreamble = true;
                _inputPreambleStart = originalPosition;
                _inputPreambleEnd = originalPosition + preamble.Length;
                _detectedInputEncoding = encoding;
                _streamInstance.Position = _inputPreambleEnd;
                _logicalPosition = _inputPreambleEnd;
            }
            else
            {
                _hasInputPreamble = false;
                _inputPreambleStart = 0;
                _inputPreambleEnd = 0;
                _detectedInputEncoding = Utf8NoBom;
                _logicalPosition = originalPosition;
            }
        }

        private static byte[] MatchPreamble(byte[] buffer, int count, out Encoding encoding)
        {
            if (Matches(buffer, count, Utf32LePreamble))
            {
                encoding = Utf32LeNoBom;
                return Utf32LePreamble;
            }

            if (Matches(buffer, count, Utf32BePreamble))
            {
                encoding = Utf32BeNoBom;
                return Utf32BePreamble;
            }

            if (Matches(buffer, count, Utf8Preamble))
            {
                encoding = Utf8NoBom;
                return Utf8Preamble;
            }

            if (Matches(buffer, count, Utf16LePreamble))
            {
                encoding = Utf16LeNoBom;
                return Utf16LePreamble;
            }

            if (Matches(buffer, count, Utf16BePreamble))
            {
                encoding = Utf16BeNoBom;
                return Utf16BePreamble;
            }

            encoding = null;
            return null;
        }

        private static Encoding WithoutPreamble(Encoding encoding)
        {
            if (encoding == null || encoding.GetPreamble().Length == 0)
            {
                return encoding ?? Utf8NoBom;
            }

            return encoding.CodePage switch
            {
                65001 => Utf8NoBom,
                1200 => Utf16LeNoBom,
                1201 => Utf16BeNoBom,
                12000 => Utf32LeNoBom,
                12001 => Utf32BeNoBom,
                _ => encoding,
            };
        }

        private static bool Matches(byte[] buffer, int count, byte[] preamble)
        {
            if (count < preamble.Length)
            {
                return false;
            }

            for (int i = 0; i < preamble.Length; i++)
            {
                if (buffer[i] != preamble[i])
                {
                    return false;
                }
            }

            return true;
        }

        private StreamWriter GetWriter()
        {
            if (_streamWriterInstance == null && !_isInputMode)
            {
                // AutoFlush is applied per write instead of through the property: the property's
                // setter flushes immediately and would add a flush the eager path did not perform.
                _streamWriterInstance = new StreamWriter(_streamInstance);
            }

            return _streamWriterInstance;
        }

        /// <summary>Exposes the backing stream to derived types for inspection.</summary>
        protected Stream StreamInstance
        {
            get => _streamInstance;
            set => _streamInstance = value;
        }

        /// <summary>Exposes the backing reader to derived types for inspection.</summary>
        protected StreamReader StreamReaderInstance
        {
            get => _streamReaderInstance;
            set => _streamReaderInstance = value;
        }

        /// <summary>
        /// Gets the underlying stream wrapped by this handle.
        /// </summary>
        internal Stream UnderlyingStream => _streamInstance;

        /// <summary>
        /// Gets whether this handle has created its buffered reader and can therefore hold
        /// characters read past the underlying stream position.
        /// </summary>
        internal bool HasBufferedInput => _streamReaderInstance != null;

        /// <summary>
        /// Discards read-ahead buffering and aligns a seekable stream with the logical consumed
        /// position so host consumers can read the exact raw remainder. Returns false when the
        /// stream cannot seek and any buffered characters must instead be read through this handle.
        /// </summary>
        internal bool TryAlignBufferedInput()
        {
            if (_streamInstance == null || !_streamInstance.CanSeek)
            {
                return false;
            }

            EnsureSeekablePreambleDetected();
            _pendingLowSurrogate = null;
            if (_streamReaderInstance != null)
            {
                ResetReaderBuffer(_logicalPosition);
            }

            return true;
        }

        /// <summary>
        /// Synchronizes this handle's logical position and buffered reader after a host consumer
        /// loaded the remaining stream directly, restoring any bytes a non-seekable loader left
        /// unread.
        /// </summary>
        internal void SynchronizeInputPosition()
        {
            if (_streamInstance is RecordingReadStream recording)
            {
                RecordingReadStream.HandoffStream handoff = _recordingHandoff;
                _recordingHandoff = null;
                if (handoff != null)
                {
                    recording.RestoreFromHandoff(handoff);
                    _streamReaderInstance = null;
                    _pendingLowSurrogate = null;
                    _pendingCarriageReturnOnRead = false;
                    _consumedInputCharacters = 0;
                    _recordingPreambleChecked = false;
                }

                return;
            }

            if (_streamInstance == null || !_streamInstance.CanSeek)
            {
                return;
            }

            long position = _streamInstance.Position;
            _pendingLowSurrogate = null;
            if (_streamReaderInstance != null)
            {
                ResetReaderBuffer(position);
            }
            else
            {
                _logicalPosition = position;
                _pendingCarriageReturnOnRead = false;
            }
        }

        /// <summary>
        /// Prepares the remaining raw input for a host loader. A recorded non-seekable input is
        /// handed off lazily so bytes after a binary chunk stay available; a seekable stream is
        /// aligned directly, or buffered with its encoding preamble for text handoff.
        /// </summary>
        internal Stream TryTakeBufferedInputAsStream()
        {
            if (_streamInstance is RecordingReadStream recording)
            {
                _pendingLowSurrogate = null;
                if (_streamReaderInstance != null && _consumedInputCharacters > 0)
                {
                    recording.DiscardConsumedCharacters(
                        _streamReaderInstance.CurrentEncoding,
                        _consumedInputCharacters
                    );
                }

                DetectRecordingPreamble(recording);
                _inputEncodingDetectionCompleted = true;
                _detectedInputEncoding ??= Utf8NoBom;

                _consumedInputCharacters = 0;
                _recordingPreambleChecked = false;
                byte[] preamble = _detectedInputPreamble;
                RecordingReadStream.HandoffStream handoff = recording.CreateHandoffStream();
                if (preamble != null && preamble.Length > 0 && !Processor.IsDumpStream(handoff))
                {
                    handoff.Prepend(preamble);
                }

                _recordingHandoff = handoff;
                _streamReaderInstance = null;
                _pendingCarriageReturnOnRead = false;
                return handoff;
            }

            if (_streamInstance == null || !_streamInstance.CanSeek)
            {
                return null;
            }

            EnsureSeekablePreambleDetected();
            if (_detectedInputPreamble == null)
            {
                return null;
            }

            if (_streamReaderInstance != null)
            {
                ResetReaderBuffer(_logicalPosition);
            }

            if (_hasInputPreamble && _streamInstance.Position == _inputPreambleStart)
            {
                _streamInstance.Position = _inputPreambleEnd;
                _logicalPosition = _inputPreambleEnd;
                if (_streamReaderInstance != null)
                {
                    ResetReaderBuffer(_inputPreambleEnd);
                }
            }

            if (Processor.IsDumpStream(_streamInstance))
            {
                return null;
            }

            _pendingLowSurrogate = null;
            MemoryStream seekableRemainder = new();
            byte[] chunk = new byte[4096];
            while (true)
            {
                int read = _streamInstance.Read(chunk, 0, chunk.Length);
                if (read <= 0)
                {
                    break;
                }

                seekableRemainder.Write(chunk, 0, read);
            }

            _logicalPosition = _streamInstance.Position;
            if (_streamReaderInstance != null)
            {
                ResetReaderBuffer(_logicalPosition);
            }
            else
            {
                _pendingCarriageReturnOnRead = false;
            }

            seekableRemainder.Position = 0;
            return PrependPreambleIfNeeded(seekableRemainder, _detectedInputPreamble);
        }

        private static MemoryStream PrependPreambleIfNeeded(MemoryStream remaining, byte[] preamble)
        {
            remaining.Position = 0;
            if (preamble == null || preamble.Length == 0 || Processor.IsDumpStream(remaining))
            {
                return remaining;
            }

            byte[] raw = remaining.ToArray();
            MemoryStream prefixed = new(preamble.Length + raw.Length);
            prefixed.Write(preamble, 0, preamble.Length);
            prefixed.Write(raw, 0, raw.Length);
            prefixed.Position = 0;
            remaining.Dispose();
            return prefixed;
        }

        /// <summary>
        /// Reads all remaining text through this handle's buffered reader, preserving characters
        /// already buffered by earlier reads such as <c>io.read</c>.
        /// </summary>
        internal string ReadRemainingText()
        {
            return ReadToEnd();
        }

        /// <summary>
        /// Skips a detected encoding preamble when a read or peek begins at the raw preamble
        /// start after a seek, discarding any reader buffer filled from that start.
        /// </summary>
        private void AlignPreambleStartForRead()
        {
            if (
                _streamInstance == null
                || !_streamInstance.CanSeek
                || !_hasInputPreamble
                || _logicalPosition != _inputPreambleStart
            )
            {
                return;
            }

            if (_streamReaderInstance != null)
            {
                ResetReaderBuffer(_inputPreambleEnd);
            }
            else
            {
                _streamInstance.Position = _inputPreambleEnd;
                _logicalPosition = _inputPreambleEnd;
                _pendingCarriageReturnOnRead = false;
            }
        }

        /// <summary>Exposes the backing writer to derived types for inspection.</summary>
        protected StreamWriter StreamWriterInstance
        {
            get => _streamWriterInstance;
            set => _streamWriterInstance = value;
        }

        private void CheckFileIsNotClosed()
        {
            if (_isClosed)
            {
                throw new ScriptRuntimeException("attempt to use a closed file");
            }
        }

        /// <inheritdoc />
        protected override bool CanRead => _isInputMode;

        /// <inheritdoc />
        protected override bool CanWrite => _canWrite;

        /// <inheritdoc />
        protected override bool Eof()
        {
            CheckFileIsNotClosed();

            if (_isInputMode)
            {
                if (_pendingLowSurrogate.HasValue)
                {
                    return false;
                }

                StreamReader reader = GetReader();
                AlignPreambleStartForRead();
                if (_streamInstance.CanSeek)
                {
                    if (!reader.EndOfStream)
                    {
                        return false;
                    }

                    return _logicalPosition >= _streamInstance.Length;
                }

                return reader.EndOfStream;
            }
            else
            {
                return false;
            }
        }

        /// <inheritdoc />
        protected override string ReadLine(bool keepNewline)
        {
            CheckFileIsNotClosed();

            using Utf16ValueStringBuilder line = ZStringBuilder.Create();
            bool readAny = false;
            bool reachedEof = false;
            bool readNewline = false;

            while (true)
            {
                int peekValue = PeekRaw();
                if (peekValue == -1)
                {
                    reachedEof = true;
                    break;
                }

                char current = (char)peekValue;

                if (current == '\n')
                {
                    ReadBuffer(1);
                    readNewline = true;
                    break;
                }

                if (current == '\r')
                {
                    ReadBuffer(1);
                    if (PeekRaw() == '\n')
                    {
                        ReadBuffer(1);
                    }
                    readNewline = true;
                    break;
                }

                string chunk = ReadBuffer(1);
                if (chunk.Length == 0)
                {
                    break;
                }

                line.Append(chunk);
                readAny = true;
            }

            if (!readAny && line.Length == 0 && reachedEof)
            {
                return null;
            }

            if (keepNewline && readNewline)
            {
                line.Append('\n');
            }

            return line.ToString();
        }

        /// <inheritdoc />
        protected override string ReadToEnd()
        {
            CheckFileIsNotClosed();

            using Utf16ValueStringBuilder remainder = ZStringBuilder.Create();

            while (true)
            {
                string chunk = ReadBuffer(4096);
                if (chunk.Length == 0)
                {
                    break;
                }

                remainder.Append(chunk);
            }

            return remainder.ToString();
        }

        /// <inheritdoc />
        protected override string ReadBuffer(int p)
        {
            CheckFileIsNotClosed();
            StreamReader reader = GetReader();
            AlignPreambleStartForRead();
            long positionBeforeRead = _streamInstance.CanSeek ? _logicalPosition : 0;
            char[] buffer = new char[p];
            int length = 0;
            bool usedPendingLowSurrogate = false;
            if (_pendingLowSurrogate.HasValue && p > 0)
            {
                buffer[0] = _pendingLowSurrogate.Value;
                _pendingLowSurrogate = null;
                length = 1;
                usedPendingLowSurrogate = true;
            }

            if (length < p)
            {
                length += reader.ReadBlock(buffer, length, p - length);
            }

            bool heldLowSurrogate = false;
            if (length > 0 && p > 0 && char.IsHighSurrogate(buffer[length - 1]))
            {
                int peek = reader.Peek();
                if (peek >= 0 && char.IsLowSurrogate((char)peek))
                {
                    _pendingLowSurrogate = (char)reader.Read();
                    heldLowSurrogate = true;
                }
            }

            if (length > 0)
            {
                Encoding encoding = reader.CurrentEncoding;
                long consumedCharacters =
                    length - (usedPendingLowSurrogate ? 1 : 0) + (heldLowSurrogate ? 1 : 0);
                if (_streamInstance.CanSeek)
                {
                    bool hasReplacementCharacter = false;
                    for (int i = 0; i < length; i++)
                    {
                        if (buffer[i] == '\uFFFD')
                        {
                            hasReplacementCharacter = true;
                            break;
                        }
                    }

                    long expectedPosition;
                    if (hasReplacementCharacter)
                    {
                        long readEnd = _streamInstance.Position;
                        int rawLength =
                            readEnd > positionBeforeRead ? (int)(readEnd - positionBeforeRead) : 0;
                        byte[] raw = new byte[rawLength];
                        if (rawLength > 0)
                        {
                            _streamInstance.Position = positionBeforeRead;
                            int filled = 0;
                            while (filled < rawLength)
                            {
                                int read = _streamInstance.Read(raw, filled, rawLength - filled);
                                if (read <= 0)
                                {
                                    break;
                                }

                                filled += read;
                            }
                        }

                        int consumedBytes = RecordingReadStream.FindConsumedByteCount(
                            encoding,
                            raw,
                            0,
                            rawLength,
                            consumedCharacters,
                            out _
                        );
                        expectedPosition = positionBeforeRead + consumedBytes;
                    }
                    else
                    {
                        long bytesRead = CountReadBytes(
                            encoding,
                            buffer,
                            length,
                            usedPendingLowSurrogate,
                            heldLowSurrogate
                        );
                        expectedPosition = positionBeforeRead + bytesRead;
                    }

                    _logicalPosition = expectedPosition;
                    ResetReaderBuffer(expectedPosition);
                }
                else if (_streamInstance is RecordingReadStream recording)
                {
                    TrackRecordingConsumedCharacters(recording, encoding, consumedCharacters);
                }
            }

            string chunk = new string(buffer, 0, length);
            return NormalizeReadChunk(chunk);
        }

        private void TrackRecordingConsumedCharacters(
            RecordingReadStream recording,
            Encoding encoding,
            long consumedCharacters
        )
        {
            if (!_recordingPreambleChecked)
            {
                _recordingPreambleChecked = true;
                byte[] preamble = encoding.GetPreamble();
                if (preamble.Length > 0 && recording.StartsWith(preamble))
                {
                    _detectedInputPreamble = preamble;
                    _detectedInputEncoding = WithoutPreamble(encoding);
                    _hasInputPreamble = true;
                    _inputPreambleStart = 0;
                    _inputPreambleEnd = preamble.Length;
                    recording.DiscardConsumedPrefix(preamble.Length);
                }
            }

            _consumedInputCharacters += consumedCharacters;
            if (recording.RetainedLength > 65536 && _consumedInputCharacters > 0)
            {
                _consumedInputCharacters -= recording.DiscardConsumedCharacters(
                    encoding,
                    _consumedInputCharacters
                );
            }
        }

        private long CountReadBytes(
            Encoding encoding,
            char[] buffer,
            int length,
            bool usedPendingLowSurrogate,
            bool heldLowSurrogate
        )
        {
            int start = usedPendingLowSurrogate ? 1 : 0;
            int count = length - start;
            if (count <= 0)
            {
                return 0;
            }

            if (heldLowSurrogate && char.IsHighSurrogate(buffer[length - 1]))
            {
                long bytes = 0;
                int before = count - 1;
                if (before > 0)
                {
                    bytes += encoding.GetByteCount(buffer, start, before);
                }

                char[] pair = { buffer[length - 1], _pendingLowSurrogate.Value };
                return bytes + encoding.GetByteCount(pair, 0, 2);
            }

            return encoding.GetByteCount(buffer, start, count);
        }

        /// <inheritdoc />
        protected override char Peek()
        {
            CheckFileIsNotClosed();
            if (_pendingLowSurrogate.HasValue)
            {
                return _pendingLowSurrogate.Value;
            }

            StreamReader reader = GetReader();
            AlignPreambleStartForRead();
            return (char)reader.Peek();
        }

        /// <inheritdoc />
        protected override void Write(string value)
        {
            WriteText(value, translateNewlines: true);
        }

        private void WriteText(string value, bool translateNewlines)
        {
            CheckFileIsNotClosed();
            string textToWrite = value;

            bool containsLineFeed = false;

            if (value != null)
            {
                for (int i = 0; i < value.Length; i++)
                {
                    if (value[i] == '\n')
                    {
                        containsLineFeed = true;
                        break;
                    }
                }
            }

            if (
                translateNewlines
                && !_isBinaryMode
                && value != null
                && Environment.NewLine != "\n"
                && containsLineFeed
            )
            {
                textToWrite = value.Replace("\n", Environment.NewLine, StringComparison.Ordinal);
            }

            StreamWriter writer = GetWriter();
            WritePreservingSurrogatePairs(writer, textToWrite);
            if (_autoFlush)
            {
                writer.Flush();
            }
        }

        /// <summary>
        /// Writes text while holding back a trailing high surrogate, so an automatic flush cannot
        /// split a surrogate pair that the next write completes.
        /// </summary>
        private void WritePreservingSurrogatePairs(StreamWriter writer, string value)
        {
            string text = value;
            if (_pendingHighSurrogate.HasValue)
            {
                text = _pendingHighSurrogate.Value + text;
                _pendingHighSurrogate = null;
            }

            if (!string.IsNullOrEmpty(text) && char.IsHighSurrogate(text[text.Length - 1]))
            {
                _pendingHighSurrogate = text[text.Length - 1];
                text = text.Substring(0, text.Length - 1);
            }

            writer.Write(text);
        }

        /// <summary>
        /// Writes one line of <c>print</c> output the way reference Lua's <c>lua_writeline</c>
        /// does: the line and its terminator, then a flush when <paramref name="flush"/> is set
        /// (Lua 5.2+). Stream failures are ignored, because reference Lua's <c>print</c> ignores
        /// write errors.
        /// </summary>
        /// <param name="line">Line text without its terminator.</param>
        /// <param name="flush">Whether to flush after the line.</param>
        internal void WritePrintLine(string line, bool flush)
        {
            try
            {
                Write(string.Concat(line, "\n"));

                // An auto-flushing handle already flushed the whole line inside Write.
                if (flush && !_autoFlush && _streamWriterInstance != null)
                {
                    FlushPendingSurrogate(_streamWriterInstance);
                    _streamWriterInstance.Flush();
                }
            }
            catch (Exception ex)
                when (ex is IOException
                    || ex is ObjectDisposedException
                    || ex is NotSupportedException
                    || ex is UnauthorizedAccessException
                    || (ex is ArgumentException && !_streamInstance.CanWrite)
                )
            {
                // Reference print discards stdout write failures; the line has nowhere to go.
            }
        }

        /// <summary>
        /// Gets whether this output handle holds buffered text or buffers later writes.
        /// </summary>
        internal bool HasBufferedOutput => !_isClosed && !_isInputMode && !_autoFlush;

        /// <summary>
        /// Writes diagnostic text through this handle so buffering and ordering match Lua
        /// writes to the same stream. Stream failures are ignored.
        /// </summary>
        /// <param name="text">Text to write without an implicit terminator.</param>
        internal void WriteDiagnosticText(string text)
        {
            if (_isClosed || string.IsNullOrEmpty(text))
            {
                return;
            }

            try
            {
                WriteText(TranslateDiagnosticNewlines(text), translateNewlines: false);
            }
#pragma warning disable CA1031 // Diagnostics must not fail the script when a host stream throws.
            catch (Exception)
#pragma warning restore CA1031
            {
                // Diagnostics have nowhere else to go when the host stream fails.
            }
        }

        /// <summary>
        /// Writes an interactive prompt through this handle and flushes it before input is read,
        /// preserving any earlier buffered output ahead of the prompt.
        /// </summary>
        /// <param name="prompt">Prompt text to write.</param>
        internal void WriteDiagnosticPrompt(string prompt)
        {
            if (_isClosed || string.IsNullOrEmpty(prompt))
            {
                return;
            }

            try
            {
                WriteText(TranslateDiagnosticNewlines(prompt), translateNewlines: false);
                if (_streamWriterInstance != null && !_autoFlush)
                {
                    FlushPendingSurrogate(_streamWriterInstance);
                    _streamWriterInstance.Flush();
                }
            }
#pragma warning disable CA1031 // Prompts must not fail the script when a host stream throws.
            catch (Exception)
#pragma warning restore CA1031
            {
                // The prompt has nowhere to go when the host stream fails.
            }
        }

        private static string TranslateDiagnosticNewlines(string value)
        {
            if (
                string.IsNullOrEmpty(value)
                || Environment.NewLine == "\n"
                || value.IndexOf('\n', StringComparison.Ordinal) < 0
            )
            {
                return value;
            }

            return value
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace("\n", Environment.NewLine, StringComparison.Ordinal);
        }

        /// <summary>
        /// Flushes text this handle buffered, for engine disposal. A handle Lua never wrote
        /// through is left alone, and stream failures are ignored, as the C runtime ignores them
        /// when reference Lua exits; scripts observe them through <c>file:flush</c>.
        /// </summary>
        internal void FlushBufferedOutput()
        {
            if (_isClosed || _streamWriterInstance == null)
            {
                return;
            }

            try
            {
                FlushPendingSurrogate(_streamWriterInstance);
                _streamWriterInstance.Flush();
            }
#pragma warning disable CA1031 // Disposal and exit flushing must contain arbitrary host stream failures.
            catch (Exception)
#pragma warning restore CA1031
            {
                // The host stream failed or was disposed first; the text has nowhere to go.
            }
        }

        private void FlushPendingSurrogate(StreamWriter writer)
        {
            if (_pendingHighSurrogate.HasValue)
            {
                writer.Write(_pendingHighSurrogate.Value);
                _pendingHighSurrogate = null;
            }
        }

        /// <inheritdoc />
        protected override int PeekRaw()
        {
            CheckFileIsNotClosed();
            if (_pendingLowSurrogate.HasValue)
            {
                return _pendingLowSurrogate.Value;
            }

            StreamReader reader = GetReader();
            AlignPreambleStartForRead();
            return reader?.Peek() ?? -1;
        }

        /// <inheritdoc />
#pragma warning disable CA1031 // Host streams can throw arbitrary exceptions; close must attempt every disposal.
        protected override string CloseCore()
        {
            CheckFileIsNotClosed();

            Exception failure = null;
            if (_streamWriterInstance != null)
            {
                try
                {
                    FlushPendingSurrogate(_streamWriterInstance);
                }
                catch (Exception ex)
                {
                    failure = ex;
                }

                try
                {
                    _streamWriterInstance.Dispose();
                }
                catch (Exception ex)
                {
                    failure ??= ex;
                }
            }

            if (_streamReaderInstance != null)
            {
                try
                {
                    _streamReaderInstance.Dispose();
                }
                catch (Exception ex)
                {
                    failure ??= ex;
                }
            }

            if (_streamInstance != null)
            {
                try
                {
                    _streamInstance.Dispose();
                }
                catch (Exception ex)
                {
                    failure ??= ex;
                }
            }

            _isClosed = true;
            _pendingCarriageReturnOnRead = false;

            if (failure != null)
            {
                throw failure;
            }

            return null;
        }
#pragma warning restore CA1031

        /// <inheritdoc />
        public override bool Flush()
        {
            CheckFileIsNotClosed();

            try
            {
                if (_streamWriterInstance != null)
                {
                    FlushPendingSurrogate(_streamWriterInstance);
                    _streamWriterInstance.Flush();
                }
                else if (!_isInputMode)
                {
                    // The writer is created lazily; still honor flush requests for output that a
                    // host buffered in the captured stream before the first Lua write.
                    _streamInstance.Flush();
                }
            }
            catch (ScriptRuntimeException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ScriptRuntimeException(ex.Message);
            }

            return true;
        }

        /// <inheritdoc />
        public override long Seek(string whence, long offset = 0)
        {
            CheckFileIsNotClosed();
            try
            {
                if (_streamWriterInstance != null)
                {
                    FlushPendingSurrogate(_streamWriterInstance);
                    _streamWriterInstance.Flush();
                }
                else if (!_isInputMode)
                {
                    _streamInstance.Flush();
                }

                if (whence != null)
                {
                    if (whence == "set")
                    {
                        _streamInstance.Seek(offset, SeekOrigin.Begin);
                    }
                    else if (whence == "cur")
                    {
                        _streamInstance.Seek(offset, SeekOrigin.Current);
                    }
                    else if (whence == "end")
                    {
                        _streamInstance.Seek(offset, SeekOrigin.End);
                    }
                    else
                    {
                        throw ScriptRuntimeException.BadArgument(
                            0,
                            "seek",
                            "invalid option '" + whence + "'"
                        );
                    }
                }

                long requestedPosition = _streamInstance.Position;
                if (requestedPosition != _logicalPosition)
                {
                    _pendingLowSurrogate = null;
                }

                _logicalPosition = requestedPosition;
                ResetReaderBuffer(requestedPosition);
                return requestedPosition;
            }
            catch (ScriptRuntimeException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ScriptRuntimeException(ex.Message);
            }
        }

        /// <inheritdoc />
        public override bool Setvbuf(string mode)
        {
            CheckFileIsNotClosed();
            try
            {
                bool autoFlush = mode == "no" || mode == "line";
                if (autoFlush)
                {
                    // The enabled auto-flush used to flush the existing writer (including its
                    // backing stream); keep that for output buffered before the first write.
                    if (_streamWriterInstance != null)
                    {
                        // A pending high surrogate stays buffered so a later low surrogate can
                        // complete it; the writer's encoder has no pending state to finalize.
                        _streamWriterInstance.Flush();
                    }
                    else if (!_isInputMode)
                    {
                        _streamInstance.Flush();
                    }
                }

                _autoFlush = autoFlush;
            }
            catch (ScriptRuntimeException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ScriptRuntimeException(ex.Message);
            }

            return true;
        }

        /// <inheritdoc />
        protected override bool SupportsRewind
        {
            get { return _streamInstance != null && _streamInstance.CanSeek; }
        }

        /// <inheritdoc />
        protected override long GetCurrentPosition()
        {
            return _logicalPosition;
        }

        /// <inheritdoc />
        protected override void ResetToPosition(long position)
        {
            if (position != _logicalPosition)
            {
                _pendingLowSurrogate = null;
            }

            _logicalPosition = position;
            ResetReaderBuffer(position);
        }

        /// <inheritdoc />
        protected internal override bool IsOpen()
        {
            return !_isClosed;
        }

        protected void ResetReaderBuffer(long targetPosition)
        {
            if (_streamReaderInstance == null || !_streamInstance.CanSeek)
            {
                return;
            }

            long currentPosition = _streamInstance.Position;
            _streamReaderInstance.DiscardBufferedData();
            if (currentPosition != targetPosition)
            {
                _streamInstance.Seek(targetPosition, SeekOrigin.Begin);
            }

            _logicalPosition = targetPosition;
            _pendingCarriageReturnOnRead = false;
        }

        /// <summary>
        /// Normalizes CRLF sequences in a read chunk to LF when not in binary mode.
        /// </summary>
        /// <param name="chunk">The raw chunk read from the stream.</param>
        /// <returns>The normalized chunk with CRLF converted to LF on Windows.</returns>
        internal string NormalizeReadChunk(string chunk)
        {
            if (_isBinaryMode)
            {
                return chunk;
            }

            if (chunk.Length == 0)
            {
                if (_pendingCarriageReturnOnRead && UsesWindowsNewLine())
                {
                    _pendingCarriageReturnOnRead = false;
                    return "\r";
                }

                return chunk;
            }

            if (!UsesWindowsNewLine())
            {
                if (_pendingCarriageReturnOnRead)
                {
                    _pendingCarriageReturnOnRead = false;
                    return "\r" + chunk;
                }

                return chunk;
            }

            bool needsBuilder = false;
            int copyStart = 0;

            if (_pendingCarriageReturnOnRead)
            {
                needsBuilder = true;
            }
            else
            {
                // Scan to see if we need normalization at all
                for (int i = 0; i < chunk.Length; i++)
                {
                    if (chunk[i] == '\r')
                    {
                        needsBuilder = true;
                        break;
                    }
                }
            }

            if (!needsBuilder)
            {
                return chunk;
            }

            using Utf16ValueStringBuilder builder = ZStringBuilder.Create();

            if (_pendingCarriageReturnOnRead)
            {
                if (chunk[0] == '\n')
                {
                    builder.Append('\n');
                    copyStart = 1;
                }
                else
                {
                    builder.Append('\r');
                }

                _pendingCarriageReturnOnRead = false;
            }

            for (int i = copyStart; i < chunk.Length; i++)
            {
                char current = chunk[i];

                if (current == '\r')
                {
                    if (i + 1 < chunk.Length)
                    {
                        if (chunk[i + 1] == '\n')
                        {
                            if (copyStart < i)
                            {
                                builder.Append(chunk.AsSpan(copyStart, i - copyStart));
                            }

                            builder.Append('\n');
                            copyStart = i + 2;
                            i++;
                            continue;
                        }
                    }
                    else
                    {
                        if (copyStart < i)
                        {
                            builder.Append(chunk.AsSpan(copyStart, i - copyStart));
                        }

                        _pendingCarriageReturnOnRead = true;
                        copyStart = chunk.Length;
                        break;
                    }
                }
            }

            if (copyStart < chunk.Length)
            {
                builder.Append(chunk.AsSpan(copyStart, chunk.Length - copyStart));
            }

            return builder.ToString();
        }

        private static bool UsesWindowsNewLine()
        {
            return Environment.NewLine == "\r\n";
        }
    }
#pragma warning restore CA1001
}
