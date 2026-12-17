using System.Text;
using Cosmos.Network.Http;

namespace HolmiumOS.Network.HTTP
{
    public class HTTPClient
    {
        private readonly URL _url;
        public int TimeoutSeconds { get; set; } = 30;

        public HTTPClient(string url)
        {
            _url = new URL(url);
        }

        public HTTPResponse Get() => Send("GET");
        public HTTPResponse Head() => Send("HEAD");
        public HTTPResponse Delete() => Send("DELETE");

        public HTTPResponse Post(string body, string contentType = "application/json") =>
            Send("POST", body, contentType);

        public HTTPResponse Put(string body, string contentType = "application/json") =>
            Send("PUT", body, contentType);

        private HTTPResponse Send(string method, string? requestBody = null, string contentType = "application/json")
        {
            if (_url.Scheme != "http" && _url.Scheme != "https")
                throw new NotSupportedException("Yalnizca HTTP ve HTTPS protokolleri desteklenir.");

            if (string.IsNullOrWhiteSpace(_url.Host))
                throw new ArgumentException("Gecersiz URL: Sunucu adi eksik.");

            if (!int.TryParse(_url.Port, out int port) || port < 1 || port > 65535)
                throw new ArgumentException("Gecersiz URL portu: " + _url.Port);

            using HttpClient client = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(Math.Max(1, TimeoutSeconds))
            };
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");

            string targetUrl = _url.ToString();
            HttpResponseMessage response = method switch
            {
                "POST" => client.Post(targetUrl, new StringContent(requestBody ?? string.Empty, Encoding.UTF8, contentType)),
                "PUT" => client.Put(targetUrl, new StringContent(requestBody ?? string.Empty, Encoding.UTF8, contentType)),
                "DELETE" => client.Delete(targetUrl),
                "HEAD" => client.Send(new HttpRequestMessage(HttpMethod.Head, targetUrl)),
                _ => client.Get(targetUrl)
            };

            using (response)
            {
                byte[] body = method == "HEAD"
                    ? Array.Empty<byte>()
                    : (response.Content.ReadAsByteArray() ?? Array.Empty<byte>());

                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string? resContentType = response.Content.Headers.ContentType?.ToString();
                if (!string.IsNullOrEmpty(resContentType))
                    headers["Content-Type"] = resContentType;

                return new HTTPResponse((int)response.StatusCode, response.ReasonPhrase ?? string.Empty, headers, body);
            }
        }
    }
}
