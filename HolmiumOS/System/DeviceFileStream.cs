
using System;
using System.IO;

namespace HolmiumOS.System
{
    public sealed class DeviceFileStream : Stream
    {
        private enum DeviceType
        {
            Null,
            Zero,
            Random
        }

        private static readonly Random RandomGenerator = new Random();
        private static readonly object RandomLock = new object();

        private readonly DeviceType _device;
        private readonly FileAccess _access;
        private bool _disposed;

        public DeviceFileStream(string path, FileAccess access)
        {
            _access = access;

            string normalized = path.ToLowerInvariant();
            _device = normalized switch
            {
                "/dev/null" => DeviceType.Null,
                "/dev/zero" => DeviceType.Zero,
                "/dev/random" => DeviceType.Random,
                _ => throw new FileNotFoundException("Unknown device file.", path)
            };
        }

        public override bool CanRead => !_disposed && (_access == FileAccess.Read || _access == FileAccess.ReadWrite);
        public override bool CanWrite => !_disposed && (_access == FileAccess.Write || _access == FileAccess.ReadWrite);
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(DeviceFileStream));
            if (!CanRead) throw new NotSupportedException("Stream is not readable.");
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException();

            if (count == 0 || _device == DeviceType.Null)
                return 0;

            if (_device == DeviceType.Zero)
            {
                Array.Clear(buffer, offset, count);
                return count;
            }

            byte[] randomBytes = new byte[count];

            lock (RandomLock)
                RandomGenerator.NextBytes(randomBytes);

            Buffer.BlockCopy(randomBytes, 0, buffer, offset, count);
            return count;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(DeviceFileStream));
            if (!CanWrite) throw new NotSupportedException("Stream is not writable.");
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException();
        }

        public override void Flush()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(DeviceFileStream));
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            _disposed = true;
            base.Dispose(disposing);
        }
    }
}