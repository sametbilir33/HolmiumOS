namespace HolmiumOS.Terminal.Shell
{
    public sealed class PipeStream : Stream
    {
        private readonly object _sync = new object();
        private readonly byte[] _buffer;
        private int _readPosition;
        private int _writePosition;
        private int _count;
        private bool _writerCompleted;
        private bool _readerCompleted;
        private bool _disposed;
        private bool _cancelled;

        public PipeStream(int capacity = 4096)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            _buffer = new byte[capacity];
        }

        public int Capacity => _buffer.Length;

        public int Available
        {
            get { lock (_sync) return _count; }
        }

        public bool IsWriterCompleted
        {
            get { lock (_sync) return _writerCompleted; }
        }

        public bool IsReaderCompleted
        {
            get { lock (_sync) return _readerCompleted; }
        }

        public override bool CanRead => !_disposed && !_readerCompleted;
        public override bool CanWrite => !_disposed && !_writerCompleted && !_readerCompleted;
        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            ValidateBuffer(buffer, offset, count);

            if (count == 0)
                return 0;

            lock (_sync)
            {
                ThrowIfDisposed();
                ThrowIfCancelled();

                while (_count == 0 && !_writerCompleted && !_readerCompleted)
                {
                    ThrowIfCancelled();
                    Monitor.Wait(_sync);
                }
                ThrowIfCancelled();

                ThrowIfDisposed();

                if (_readerCompleted)
                    throw new ObjectDisposedException(nameof(PipeStream));

                if (_count == 0)
                    return 0;

                int bytesToRead = Math.Min(count, _count);
                int firstPart = Math.Min(bytesToRead, _buffer.Length - _readPosition);

                Buffer.BlockCopy(_buffer, _readPosition, buffer, offset, firstPart);

                int secondPart = bytesToRead - firstPart;

                if (secondPart > 0)
                    Buffer.BlockCopy(_buffer, 0, buffer, offset + firstPart, secondPart);

                _readPosition = (_readPosition + bytesToRead) % _buffer.Length;
                _count -= bytesToRead;

                Monitor.PulseAll(_sync);

                return bytesToRead;
            }
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            ValidateBuffer(buffer, offset, count);

            lock (_sync)
            {
                ThrowIfDisposed();
                ThrowIfCancelled();

                if (_writerCompleted)
                    throw new InvalidOperationException("Pipe writer has been completed.");

                int written = 0;

                while (written < count)
                {
                    while (_count == _buffer.Length && !_readerCompleted)
                    {
                        ThrowIfCancelled();
                        Monitor.Wait(_sync);
                    }
                    ThrowIfCancelled();

                    ThrowIfDisposed();

                    if (_readerCompleted)
                        throw new IOException("Pipe reader has been closed.");

                    int available = _buffer.Length - _count;
                    int remaining = count - written;
                    int bytesToWrite = Math.Min(available, remaining);
                    int firstPart = Math.Min(bytesToWrite, _buffer.Length - _writePosition);

                    Buffer.BlockCopy(buffer, offset + written, _buffer, _writePosition, firstPart);

                    int secondPart = bytesToWrite - firstPart;

                    if (secondPart > 0)
                        Buffer.BlockCopy(buffer, offset + written + firstPart, _buffer, 0, secondPart);

                    _writePosition = (_writePosition + bytesToWrite) % _buffer.Length;
                    _count += bytesToWrite;
                    written += bytesToWrite;

                    Monitor.PulseAll(_sync);
                }
            }

            if (_readerCompleted)
                throw new IOException("Pipe reader has been closed.");
        }

        public void CompleteWriting()
        {
            lock (_sync)
            {
                _writerCompleted = true;
                Monitor.PulseAll(_sync);
            }
        }

        public void CompleteReading()
        {
            lock (_sync)
            {
                _readerCompleted = true;
                Monitor.PulseAll(_sync);
            }
        }

        public void Cancel()
        {
            lock (_sync)
            {
                _cancelled = true;
                Monitor.PulseAll(_sync);
            }
        }

        private void ThrowIfCancelled()
        {
            if (_cancelled) throw new OperationCanceledException("Pipeline cancelled.");
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        private static void ValidateBuffer(byte[] buffer, int offset, int count)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));

            if (offset < 0 || count < 0 || offset > buffer.Length - count)
                throw new ArgumentOutOfRangeException();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(PipeStream));
        }

        protected override void Dispose(bool disposing)
        {
            lock (_sync)
            {
                _disposed = true;
                _writerCompleted = true;
                _readerCompleted = true;
                Monitor.PulseAll(_sync);
            }

            base.Dispose(disposing);
        }
    }
}