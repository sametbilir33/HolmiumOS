using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace HolmiumOS.Network.FTP
{
    public class FTPClient : IDisposable
    {
        private TcpClient? _control;
        private NetworkStream? _controlStream;
        private string _host = string.Empty;
        private int _port = 21;

        public bool IsConnected => _control != null && _control.Connected;
        public string LastResponse { get; private set; } = string.Empty;

        public bool Connect(string host, int port = 21)
        {
            Disconnect();
            _host = host?.Trim() ?? string.Empty;
            _port = port;

            _control = new TcpClient();
            _control.Connect(_host, _port);
            _controlStream = _control.GetStream();

            string greeting = ReadResponse();
            return greeting.StartsWith("220", StringComparison.Ordinal);
        }

        public bool Login(string username = "anonymous", string password = "anonymous@holmiumos.local")
        {
            if (_controlStream == null)
                return false;

            string userResp = SendCommand("USER " + username);
            if (userResp.StartsWith("230", StringComparison.Ordinal))
                return true;

            if (!userResp.StartsWith("331", StringComparison.Ordinal))
                return false;

            string passResp = SendCommand("PASS " + password);
            return passResp.StartsWith("230", StringComparison.Ordinal);
        }

        public List<string> ListDirectory(string path = "")
        {
            var entries = new List<string>();
            if (_controlStream == null)
                return entries;

            SendCommand("TYPE A");
            using TcpClient? dataClient = OpenPassiveDataConnection();
            if (dataClient == null)
                return entries;

            string listCmd = string.IsNullOrWhiteSpace(path) ? "LIST" : "LIST " + path;
            string resp = SendCommand(listCmd);
            if (!resp.StartsWith("150", StringComparison.Ordinal) && !resp.StartsWith("125", StringComparison.Ordinal))
                return entries;

            byte[] data = ReadAllBytes(dataClient.GetStream());
            dataClient.Close();
            ReadResponse();

            string text = Encoding.UTF8.GetString(data);
            foreach (string line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                entries.Add(line.Trim());

            return entries;
        }

        public byte[] DownloadFile(string remotePath)
        {
            if (_controlStream == null || string.IsNullOrWhiteSpace(remotePath))
                return Array.Empty<byte>();

            SendCommand("TYPE I");
            using TcpClient? dataClient = OpenPassiveDataConnection();
            if (dataClient == null)
                return Array.Empty<byte>();

            string resp = SendCommand("RETR " + remotePath);
            if (!resp.StartsWith("150", StringComparison.Ordinal) && !resp.StartsWith("125", StringComparison.Ordinal))
                return Array.Empty<byte>();

            byte[] data = ReadAllBytes(dataClient.GetStream());
            dataClient.Close();
            ReadResponse();
            return data;
        }

        public bool UploadFile(string remotePath, byte[] data)
        {
            if (_controlStream == null || string.IsNullOrWhiteSpace(remotePath))
                return false;

            SendCommand("TYPE I");
            using TcpClient? dataClient = OpenPassiveDataConnection();
            if (dataClient == null)
                return false;

            string resp = SendCommand("STOR " + remotePath);
            if (!resp.StartsWith("150", StringComparison.Ordinal) && !resp.StartsWith("125", StringComparison.Ordinal))
                return false;

            byte[] payload = data ?? Array.Empty<byte>();
            dataClient.GetStream().Write(payload, 0, payload.Length);
            dataClient.Close();
            string done = ReadResponse();
            return done.StartsWith("226", StringComparison.Ordinal);
        }

        public bool MakeDirectory(string path) =>
            _controlStream != null && SendCommand("MKD " + path).StartsWith("257", StringComparison.Ordinal);

        public bool DeleteFile(string path) =>
            _controlStream != null && SendCommand("DELE " + path).StartsWith("250", StringComparison.Ordinal);

        public void Disconnect()
        {
            if (_control != null)
            {
                try { SendCommand("QUIT"); } catch { }
                try { _controlStream?.Close(); } catch { }
                try { _control.Close(); } catch { }
                _controlStream = null;
                _control = null;
            }
        }

        private string SendCommand(string command)
        {
            if (_controlStream == null)
                return string.Empty;

            byte[] bytes = Encoding.ASCII.GetBytes(command + "\r\n");
            _controlStream.Write(bytes, 0, bytes.Length);
            return ReadResponse();
        }

        private string ReadResponse()
        {
            if (_controlStream == null)
                return string.Empty;

            byte[] buffer = new byte[4096];
            int read = _controlStream.Read(buffer, 0, buffer.Length);
            LastResponse = read > 0 ? Encoding.ASCII.GetString(buffer, 0, read).Trim() : string.Empty;
            return LastResponse;
        }

        private TcpClient? OpenPassiveDataConnection()
        {
            string resp = SendCommand("PASV");
            int start = resp.IndexOf('(');
            int end = resp.IndexOf(')');
            if (start < 0 || end <= start)
                return null;

            string[] parts = resp.Substring(start + 1, end - start - 1).Split(',');
            if (parts.Length != 6)
                return null;

            if (!byte.TryParse(parts[0], out byte a) ||
                !byte.TryParse(parts[1], out byte b) ||
                !byte.TryParse(parts[2], out byte c) ||
                !byte.TryParse(parts[3], out byte d) ||
                !int.TryParse(parts[4], out int p1) ||
                !int.TryParse(parts[5], out int p2))
                return null;

            int dataPort = p1 * 256 + p2;
            string dataHost = $"{a}.{b}.{c}.{d}";
            var dataClient = new TcpClient();
            dataClient.Connect(dataHost, dataPort);
            return dataClient;
        }

        private static byte[] ReadAllBytes(NetworkStream stream)
        {
            using var ms = new MemoryStream();
            byte[] buffer = new byte[4096];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                ms.Write(buffer, 0, read);
            return ms.ToArray();
        }

        public void Dispose() => Disconnect();
    }
}
