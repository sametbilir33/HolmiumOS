using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HolmiumOS.Network.HTTP;

namespace HolmiumOS.Network.Web
{
    public sealed class CrawlResult
    {
        public string Url { get; }
        public int StatusCode { get; }
        public string Title { get; }
        public List<string> Links { get; }

        public CrawlResult(string url, int statusCode, string title, List<string> links)
        {
            Url = url;
            StatusCode = statusCode;
            Title = title;
            Links = links;
        }
    }

    public static class WebCrawler
    {
        private static readonly Regex LinkRegex = new Regex(
            @"href\s*=\s*[""']([^""'#]+)[""']",
            RegexOptions.IgnoreCase);

        private static readonly Regex TitleRegex = new Regex(
            @"<title[^>]*>(.*?)</title>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        public static List<CrawlResult> Crawl(string startUrl, int maxPages = 5)
        {
            var results = new List<CrawlResult>();
            if (string.IsNullOrWhiteSpace(startUrl) || maxPages < 1)
                return results;

            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<string>();
            queue.Enqueue(startUrl.Trim());

            while (queue.Count > 0 && results.Count < maxPages)
            {
                string current = queue.Dequeue();
                if (!visited.Add(current))
                    continue;

                try
                {
                    var client = new HTTPClient(current) { TimeoutSeconds = 10 };
                    HTTPResponse response = client.Get();
                    string html = global::System.Text.Encoding.UTF8.GetString(response.Body);

                    string title = "";
                    Match titleMatch = TitleRegex.Match(html);
                    if (titleMatch.Success)
                        title = titleMatch.Groups[1].Value.Trim();

                    var links = new List<string>();
                    foreach (Match match in LinkRegex.Matches(html))
                    {
                        string rawHref = match.Groups[1].Value.Trim();
                        string? resolved = ResolveLink(current, rawHref);
                        if (resolved != null && !links.Contains(resolved))
                        {
                            links.Add(resolved);
                            if (!visited.Contains(resolved) && queue.Count + results.Count < maxPages * 3)
                                queue.Enqueue(resolved);
                        }
                    }

                    results.Add(new CrawlResult(current, response.StatusCode, title, links));
                }
                catch
                {
                    results.Add(new CrawlResult(current, 0, "Baglanti hatasi", new List<string>()));
                }
            }

            return results;
        }

        private static string? ResolveLink(string baseUrl, string href)
        {
            if (string.IsNullOrWhiteSpace(href) ||
                href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                return null;

            if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return href;

            var parsed = new URL(baseUrl);
            string origin = parsed.Scheme + "://" + parsed.Host;
            if (href.StartsWith("/"))
                return origin + href;

            return origin + "/" + href.TrimStart('/');
        }
    }
}
