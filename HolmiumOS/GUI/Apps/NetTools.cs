using System;
using System.Collections.Generic;
using System.IO;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Network.FTP;
using HolmiumOS.Network.HTTP;
using HolmiumOS.Network.Web;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
    public class NetTools : AppBase
    {
        private TabControl? _tabs;

        // HTTPS Istemcisi
        private TextBox? _httpUrlInput;
        private RichTextBox? _httpOutput;
        private Label? _httpStatusLabel;

        // FTP Istemcisi
        private TextBox? _ftpHostInput;
        private TextBox? _ftpUserInput;
        private TextBox? _ftpPassInput;
        private ListBox? _ftpListBox;
        private Label? _ftpStatusLabel;
        private readonly FTPClient _ftpClient = new FTPClient();

        // Web Crawler
        private TextBox? _crawlUrlInput;
        private ListBox? _crawlResultsBox;
        private Label? _crawlStatusLabel;

        public NetTools() : base("Ag Araclari")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Ag Araclari (HTTPS / FTP / Crawler)";

            _tabs = new TabControl(12, 12, 620, 460);
            _tabs.SelectedIndexChanged = _ => Init.MarkSceneDirty();

            BuildHttpTab(_tabs.AddTab("HTTPS Tarayici", showCloseButton: false));
            BuildFtpTab(_tabs.AddTab("FTP (CosmosFTP)", showCloseButton: false));
            BuildCrawlerTab(_tabs.AddTab("Web Crawler", showCloseButton: false));

            _tabs.SelectedIndex = 0;
            _tabs.SyncTabVisibility();

            Window.AddControl(_tabs);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void BuildHttpTab(TabPage page)
        {
            page.AddControl(new Label("URL (http:// veya https://):", 14, 12));
            _httpUrlInput = new TextBox(14, 36, 480, 36)
            {
                Text = "https://example.com/",
                MaxLength = 256
            };
            page.AddControl(_httpUrlInput);

            var goBtn = new Button("GET", 506, 36, 98, 36) { ClickAction = () => SendHttpRequest("GET") };
            page.AddControl(goBtn);

            _httpStatusLabel = new Label("Hazir", 14, 80) { Width = 590 };
            page.AddControl(_httpStatusLabel);

            _httpOutput = new RichTextBox(14, 106, 590, 304);
            page.AddControl(_httpOutput);
        }

        private void SendHttpRequest(string method)
        {
            if (_httpUrlInput == null || _httpOutput == null || _httpStatusLabel == null)
                return;

            try
            {
                _httpStatusLabel.Text = "Istek gonderiliyor...";
                Init.MarkSceneDirty();

                var client = new HTTPClient(_httpUrlInput.Text.Trim());
                HTTPResponse response = method == "HEAD" ? client.Head() : client.Get();
                _httpStatusLabel.Text = $"Durum: {response.StatusCode} {response.StatusText} ({response.Body.Length} bayt)";
                _httpOutput.Text = global::System.Text.Encoding.UTF8.GetString(response.Body);
            }
            catch (Exception ex)
            {
                _httpStatusLabel.Text = "Hata: " + ex.Message;
                _httpOutput.Text = "";
            }
            Init.MarkSceneDirty();
        }

        private void BuildFtpTab(TabPage page)
        {
            page.AddControl(new Label("Sunucu:", 14, 12));
            _ftpHostInput = new TextBox(14, 34, 210, 34) { Text = "10.0.2.2", MaxLength = 64 };
            page.AddControl(_ftpHostInput);

            page.AddControl(new Label("Kullanici:", 236, 12));
            _ftpUserInput = new TextBox(236, 34, 130, 34) { Text = "anonymous", MaxLength = 32 };
            page.AddControl(_ftpUserInput);

            page.AddControl(new Label("Parola:", 378, 12));
            _ftpPassInput = new TextBox(378, 34, 120, 34) { Text = "", PasswordMode = true, MaxLength = 64 };
            page.AddControl(_ftpPassInput);

            var connectBtn = new Button("Baglan", 508, 34, 96, 34) { ClickAction = ConnectFtp };
            page.AddControl(connectBtn);

            _ftpListBox = new ListBox(14, 80, 590, 240);
            page.AddControl(_ftpListBox);

            var downloadBtn = new Button("Seciliyi Indir", 14, 332, 160, 36) { ClickAction = DownloadSelectedFtp };
            var refreshBtn = new Button("Listeyi Yenile", 186, 332, 150, 36) { ClickAction = RefreshFtpList };
            page.AddControl(downloadBtn);
            page.AddControl(refreshBtn);

            _ftpStatusLabel = new Label("Bagli degil", 14, 380) { Width = 590 };
            page.AddControl(_ftpStatusLabel);
        }

        private void ConnectFtp()
        {
            if (_ftpHostInput == null || _ftpUserInput == null || _ftpPassInput == null || _ftpStatusLabel == null)
                return;

            try
            {
                if (_ftpClient.Connect(_ftpHostInput.Text.Trim(), 21) &&
                    _ftpClient.Login(_ftpUserInput.Text.Trim(), _ftpPassInput.Text))
                {
                    _ftpStatusLabel.Text = "FTP baglantisi kuruldu.";
                    RefreshFtpList();
                }
                else
                {
                    _ftpStatusLabel.Text = "FTP baglantisi veya giris basarisiz: " + _ftpClient.LastResponse;
                }
            }
            catch (Exception ex)
            {
                _ftpStatusLabel.Text = "FTP hatasi: " + ex.Message;
            }
            Init.MarkSceneDirty();
        }

        private void RefreshFtpList()
        {
            if (_ftpListBox == null || _ftpStatusLabel == null)
                return;

            _ftpListBox.Clear();
            List<string> items = _ftpClient.ListDirectory();
            foreach (string item in items)
                _ftpListBox.AddItem(item);

            _ftpStatusLabel.Text = $"{items.Count} oge listelendi.";
            Init.MarkSceneDirty();
        }

        private void DownloadSelectedFtp()
        {
            if (_ftpListBox == null || _ftpStatusLabel == null)
                return;

            string? selected = _ftpListBox.GetSelectedItem();
            if (string.IsNullOrWhiteSpace(selected))
            {
                _ftpStatusLabel.Text = "Indirmek icin bir dosya secin.";
                Init.MarkSceneDirty();
                return;
            }

            string[] parts = selected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string fileName = parts.Length > 0 ? parts[parts.Length - 1] : selected;
            byte[] data = _ftpClient.DownloadFile(fileName);
            if (data.Length == 0)
            {
                _ftpStatusLabel.Text = "Dosya indirilemedi veya bos.";
                Init.MarkSceneDirty();
                return;
            }

            string targetPath = UserManager.HomeDirectory.TrimEnd('/') + "/" + fileName;
            FileSystemManager.WriteBytes(targetPath, data);
            _ftpStatusLabel.Text = $"Indirildi: {targetPath} ({data.Length} bayt)";
            Init.MarkSceneDirty();
        }

        private void BuildCrawlerTab(TabPage page)
        {
            page.AddControl(new Label("Baslangic URL'si:", 14, 12));
            _crawlUrlInput = new TextBox(14, 36, 480, 36)
            {
                Text = "https://example.com/",
                MaxLength = 256
            };
            page.AddControl(_crawlUrlInput);

            var crawlBtn = new Button("Tara", 506, 36, 98, 36) { ClickAction = RunCrawler };
            page.AddControl(crawlBtn);

            _crawlResultsBox = new ListBox(14, 84, 590, 290);
            page.AddControl(_crawlResultsBox);

            _crawlStatusLabel = new Label("Hazir (en fazla 5 sayfa taranir)", 14, 386) { Width = 590 };
            page.AddControl(_crawlStatusLabel);
        }

        private void RunCrawler()
        {
            if (_crawlUrlInput == null || _crawlResultsBox == null || _crawlStatusLabel == null)
                return;

            _crawlResultsBox.Clear();
            _crawlStatusLabel.Text = "Taraniyor...";
            Init.MarkSceneDirty();

            List<CrawlResult> results = WebCrawler.Crawl(_crawlUrlInput.Text.Trim(), maxPages: 5);
            foreach (CrawlResult r in results)
                _crawlResultsBox.AddItem($"[{r.StatusCode}] {r.Url} ({r.Links.Count} link)");

            _crawlStatusLabel.Text = $"{results.Count} sayfa tarandi.";
            Init.MarkSceneDirty();
        }

        public override void Close()
        {
            _ftpClient.Dispose();
        }
    }
}
