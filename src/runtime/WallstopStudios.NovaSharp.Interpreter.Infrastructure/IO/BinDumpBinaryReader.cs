namespace WallstopStudios.NovaSharp.Interpreter.Infrastructure.IO
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;

    /// <summary>
    /// "Optimized" BinaryReader which shares strings and use a dumb compression for integers
    /// </summary>
    internal class BinDumpBinaryReader : BinaryReader
    {
        private readonly Encoding _encoding;

        /// <summary>
        /// Initializes a reader that uses the default encoding.
        /// </summary>
        public BinDumpBinaryReader(Stream s)
            : base(s)
        {
            _encoding = Encoding.UTF8;
        }

        /// <summary>
        /// Initializes a reader using the specified encoding.
        /// </summary>
        public BinDumpBinaryReader(Stream s, Encoding e)
            : base(s, e)
        {
            _encoding = e;
        }

        private readonly List<string> _strings = new();

        /// <summary>
        /// Reads an int32 using the compressed encoding (1, 2, or 4 bytes).
        /// </summary>
        public override int ReadInt32()
        {
            sbyte b = base.ReadSByte();

            if (b == 0x7F)
            {
                return (int)base.ReadInt16();
            }
            else if (b == 0x7E)
            {
                return (int)base.ReadInt32();
            }
            else
            {
                return (int)b;
            }
        }

        /// <summary>
        /// Reads an unsigned int32 using the compressed encoding (1, 2, or 4 bytes).
        /// </summary>
        public override uint ReadUInt32()
        {
            byte b = base.ReadByte();

            if (b == 0x7F)
            {
                return (uint)base.ReadUInt16();
            }
            else if (b == 0x7E)
            {
                return (uint)base.ReadUInt32();
            }
            else
            {
                return (uint)b;
            }
        }

        /// <summary>
        /// Reads a string using the shared string table (deduplicates repeated values).
        /// </summary>
        public override string ReadString()
        {
            int pos = ReadInt32();

            if (pos < 0)
            {
                throw new IOException("Invalid string map reference");
            }
            else if (pos < _strings.Count)
            {
                return _strings[pos];
            }
            else if (pos == _strings.Count)
            {
                string str = ReadRawString();
                _strings.Add(str);
                return str;
            }
            else
            {
                throw new IOException("string map failure");
            }
        }

        private string ReadRawString()
        {
            uint length = 0;
            int shift = 0;
            while (true)
            {
                byte value = base.ReadByte();
                int bits = value & 0x7F;
                if (shift == 28 && (bits & 0x78) != 0)
                {
                    throw new IOException("Invalid string length");
                }

                length |= (uint)bits << shift;
                if ((value & 0x80) == 0)
                {
                    if (shift > 0 && bits == 0)
                    {
                        throw new IOException("Invalid string length");
                    }

                    break;
                }

                if (shift == 28)
                {
                    throw new IOException("Invalid string length");
                }

                shift += 7;
            }

            if (length > int.MaxValue)
            {
                throw new IOException("Invalid string length");
            }

            int remaining = (int)length;
            if (remaining == 0)
            {
                return string.Empty;
            }

            if (remaining <= 4096)
            {
                byte[] raw = new byte[remaining];
                int offset = 0;
                while (offset < raw.Length)
                {
                    int read = BaseStream.Read(raw, offset, raw.Length - offset);
                    if (read <= 0)
                    {
                        throw new EndOfStreamException();
                    }

                    offset += read;
                }

                return _encoding.GetString(raw);
            }

            using MemoryStream buffer = new(256);
            byte[] chunk = new byte[256];
            while (remaining > 0)
            {
                int read = BaseStream.Read(chunk, 0, Math.Min(chunk.Length, remaining));
                if (read <= 0)
                {
                    throw new EndOfStreamException();
                }

                buffer.Write(chunk, 0, read);
                remaining -= read;
            }

            return _encoding.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        }
    }
}
