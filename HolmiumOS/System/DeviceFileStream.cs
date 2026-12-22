using System;
using System.IO;
using System.Security.Cryptography;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.System
{
    public sealed class DeviceFileStream : Stream
    {
        private const string LogSource = "DeviceFileStream";

        private enum DeviceType
        {
            Null,
            Zero,
            Random
        }

        private readonly DeviceType _device;
        private readonly FileAccess _access;
        private bool _disposed;

        public DeviceFileStream(string path, FileAccess access)
        {
            _access = access;

            string normalized = NormalizeDevicePath(path);
            switch (normalized)
            {
                case "/dev/null":
                    _device = DeviceType.Null;
                    break;
                case "/dev/zero":
                    _device = DeviceType.Zero;
                    break;
                case "/dev/random":
                    _device = DeviceType.Random;
                    break;
                default:
                    LogManager.Warning(LogSource, $"Bilinmeyen aygit dosyasi: {path}");
                    throw new FileNotFoundException("Unknown device file.", path);
            }
        }

        public override bool CanRead => !_disposed && (_access == FileAccess.Read || _access == FileAccess.ReadWrite);
        public override bool CanWrite => !_disposed && (_access == FileAccess.Write || _access == FileAccess.ReadWrite);
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DeviceFileStream));

            if (!CanRead)
            {
                LogManager.Warning(LogSource, $"Okuma desteklenmiyor ({_device}, {_access}).");
                throw new NotSupportedException("Stream is not readable.");
            }

            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));

            if (offset < 0 || count < 0 || offset + count > buffer.Length)
                throw new ArgumentOutOfRangeException();

            if (count == 0 || _device == DeviceType.Null)
                return 0;

            if (_device == DeviceType.Zero)
            {
                Array.Clear(buffer, offset, count);
                return count;
            }

            RandomNumberGenerator.Fill(buffer.AsSpan(offset, count));
            return count;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DeviceFileStream));

            if (!CanWrite)
            {
                LogManager.Warning(LogSource, $"Yazma desteklenmiyor ({_device}, {_access}).");
                throw new NotSupportedException("Stream is not writable.");
            }

            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));

            if (offset < 0 || count < 0 || offset + count > buffer.Length)
                throw new ArgumentOutOfRangeException();
        }

        public override void Flush()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DeviceFileStream));
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                _disposed = true;
                if (disposing)
                    LogManager.Debug(LogSource, $"{_device} stream kapatildi.");
            }

            base.Dispose(disposing);
        }

        private static string NormalizeDevicePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            string trimmed = path.Trim().Replace('\\', '/').ToLowerInvariant();
            while (trimmed.Length > 1 && trimmed.EndsWith("/"))
                trimmed = trimmed.Substring(0, trimmed.Length - 1);

            return trimmed;
        }
    }
}