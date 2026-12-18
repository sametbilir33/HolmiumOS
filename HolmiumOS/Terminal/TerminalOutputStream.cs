
using System;
using System.IO;
using System.Text;

namespace HolmiumOS.Terminal
{
    public sealed class TerminalOutputStream : Stream
    {
        private readonly TerminalSession _session;
        private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();
        private readonly object _lock = new object();
        private bool _disposed;

        public TerminalOutputStream(TerminalSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => !_disposed;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(TerminalOutputStream));
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0 || count < 0 || offset > buffer.Length - count) throw new ArgumentOutOfRangeException();
            if (count == 0) return;

            lock (_lock)
            {
                char[] chars = new char[_decoder.GetCharCount(buffer, offset, count, false)];
                int charCount = _decoder.GetChars(buffer, offset, count, chars, 0, false);
                if (charCount > 0) _session.Write(new string(chars, 0, charCount));
            }
        }

        public override void Flush()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(TerminalOutputStream));

            lock (_lock)
            {
                char[] chars = new char[_decoder.GetCharCount(Array.Empty<byte>(), 0, 0, true)];
                int charCount = _decoder.GetChars(Array.Empty<byte>(), 0, 0, chars, 0, true);
                if (charCount > 0) _session.Write(new string(chars, 0, charCount));
                _decoder.Reset();
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing) Flush();
            _disposed = true;
            base.Dispose(disposing);
        }
    }
}