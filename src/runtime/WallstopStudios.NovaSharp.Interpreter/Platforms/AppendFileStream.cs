namespace WallstopStudios.NovaSharp.Interpreter.Platforms
{
    using System;
    using System.IO;

    /// <summary>
    /// Wraps a seekable stream opened in append mode so every write lands at the current end of
    /// the file even after a seek or read, matching C <c>fopen</c> append semantics.
    /// </summary>
    internal sealed class AppendFileStream : Stream
    {
        private readonly Stream _inner;

        internal AppendFileStream(Stream inner)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        public override bool CanRead => _inner.CanRead;

        public override bool CanSeek => _inner.CanSeek;

        public override bool CanWrite => _inner.CanWrite;

        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => _inner.Position = value;
        }

        public override void Flush()
        {
            _inner.Flush();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return _inner.Read(buffer, offset, count);
        }

        public override int Read(Span<byte> buffer)
        {
            return _inner.Read(buffer);
        }

        public override int ReadByte()
        {
            return _inner.ReadByte();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            return _inner.Seek(offset, origin);
        }

        public override void SetLength(long value)
        {
            _inner.SetLength(value);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            _inner.Seek(0, SeekOrigin.End);
            _inner.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            _inner.Seek(0, SeekOrigin.End);
            _inner.Write(buffer);
        }

        public override void WriteByte(byte value)
        {
            _inner.Seek(0, SeekOrigin.End);
            _inner.WriteByte(value);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
