using System.Text;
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

        private TextBox? _httpUrlInput;
        private RichTextBox? _httpOutput;
        private Label? _httpStatusLabel;

        private TextBox? _ftpHostInput;
        private TextBox? _ftpUserInput;
        private TextBox? _ftpPassInput;
        private ListBox? _ftpListBox;
        private Label? _ftpStatusLabel;
        private readonly FTPClient _ftpClient = new FTPClient();

        private TextBox? _crawlUrlInput;
        private ListBox? _crawlResultsBox;
        private Label? _crawlStatusLabel;

        private readonly object _operationLock = new object();
        private Thread? _workerThread;
        private Action? _pendingUiAction;
        private Label? _activeStatusLabel;
        private volatile bool _cancelRequested;
        private volatile bool _operationRunning;
        private volatile bool _closing;
        private string _operationStatus = "Hazir";

        public bool IsOperationRunning => _operationRunning;
        public string OperationStatus => _operationStatus;

        public NetTools() : base("Ag Araclari")
        {
        }

        public override void Load()
        {
            _closing = false;

            if (Window == null)
                return;

            Window.Title = "Ag Araclari (HTTPS / FTP / Crawler)";

            _tabs = new TabControl(12, 12, 620, 460)
            {
                SelectedIndexChanged = _ => Init.MarkSceneDirty()
            };

            BuildHttpTab(_tabs.AddTab("HTTPS Tarayici", showCloseButton: false));
            BuildFtpTab(_tabs.AddTab("FTP (CosmosFTP)", showCloseButton: false));
            BuildCrawlerTab(_tabs.AddTab("Web Crawler", showCloseButton: false));

            _tabs.SelectedIndex = 0;
            _tabs.SyncTabVisibility();

            Window.AddControl(_tabs);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private bool StartOperation(string name, Label? statusLabel, Func<Action> operation)
        {
            lock (_operationLock)
            {
                if (_operationRunning || _pendingUiAction != null)
                {
                    SendNotification("Ag islemi", "Baska bir ag islemi devam ediyor.", NotificationType.Warning);
                    return false;
                }

                _cancelRequested = false;
                _operationRunning = true;
                _activeStatusLabel = statusLabel;
                _operationStatus = name + " baslatiliyor...";

                if (statusLabel != null)
                    statusLabel.Text = _operationStatus;

                _workerThread = new Thread(() =>
                {
                    Action? uiAction = null;

                    try
                    {
                        _operationStatus = name + " calisiyor...";
                        uiAction = operation();
                        if (_cancelRequested)
                            _operationStatus = "Iptal edildi";
                        else
                            _operationStatus = "Tamamlandi";
                    }
                    catch (Exception ex)
                    {
                        string error = ex.Message;
                        _operationStatus = "Hata: " + error;
                        uiAction = () =>
                        {
                            if (statusLabel != null)
                                statusLabel.Text = "Hata: " + error;

                            SendNotification("Ag islemi hatasi", error, NotificationType.Error);
                        };
                    }
                    finally
                    {
                        lock (_operationLock)
                        {
                            if (!_closing && !_cancelRequested)
                                _pendingUiAction = uiAction;

                            _operationRunning = false;

                            if (_closing)
                                _ftpClient.Dispose();
                        }
                    }
                });

                _workerThread.Start();
                Init.MarkSceneDirty();
                return true;
            }
        }

        public void CancelOperation()
        {
            if (!_operationRunning)
                return;

            _cancelRequested = true;
            _operationStatus = "Iptal isteniyor...";
        }

        public override void Update()
        {
            base.Update();

            Action? uiAction = null;

            lock (_operationLock)
            {
                if (_pendingUiAction != null)
                {
                    uiAction = _pendingUiAction;
                    _pendingUiAction = null;
                }
            }

            if (_activeStatusLabel != null)
                _activeStatusLabel.Text = _operationStatus;

            if (uiAction != null)
                uiAction();

            if (uiAction != null || _operationRunning)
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

            string url = _httpUrlInput.Text.Trim();

            _httpOutput.Text = "";
            StartOperation("HTTP istegi", _httpStatusLabel, () =>
            {
                var client = new HTTPClient(url);
                HTTPResponse response = method == "HEAD" ? client.Head() : client.Get();

                if (_cancelRequested)
                    return () => { };

                string output = Encoding.UTF8.GetString(response.Body);
                string status = $"Durum: {response.StatusCode} {response.StatusText} ({response.Body.Length} bayt)";

                return () =>
                {
                    if (_httpOutput != null)
                        _httpOutput.Text = output;

                    if (_httpStatusLabel != null)
                        _httpStatusLabel.Text = status;
                };
            });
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

            string host = _ftpHostInput.Text.Trim();
            string username = _ftpUserInput.Text.Trim();
            string password = _ftpPassInput.Text;

            StartOperation("FTP baglantisi", _ftpStatusLabel, () =>
            {
                if (!_ftpClient.Connect(host, 21))
                    throw new Exception("FTP baglantisi basarisiz: " + _ftpClient.LastResponse);

                if (_cancelRequested)
                {
                    _ftpClient.Disconnect();
                    return () => { };
                }

                if (!_ftpClient.Login(username, password))
                    throw new Exception("FTP girisi basarisiz: " + _ftpClient.LastResponse);

                if (_cancelRequested)
                    return () => { };

                List<string> items = _ftpClient.ListDirectory();

                return () =>
                {
                    if (_ftpListBox != null)
                    {
                        _ftpListBox.Clear();
                        foreach (string item in items)
                            _ftpListBox.AddItem(item);
                    }

                    if (_ftpStatusLabel != null)
                        _ftpStatusLabel.Text = $"FTP baglantisi kuruldu. {items.Count} oge listelendi.";
                };
            });
        }

        private void RefreshFtpList()
        {
            if (_ftpListBox == null || _ftpStatusLabel == null)
                return;

            StartOperation("FTP listeleme", _ftpStatusLabel, () =>
            {
                List<string> items = _ftpClient.ListDirectory();

                if (_cancelRequested)
                    return () => { };

                return () =>
                {
                    if (_ftpListBox != null)
                    {
                        _ftpListBox.Clear();
                        foreach (string item in items)
                            _ftpListBox.AddItem(item);
                    }

                    if (_ftpStatusLabel != null)
                        _ftpStatusLabel.Text = $"{items.Count} oge listelendi.";
                };
            });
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
            string targetPath = UserManager.HomeDirectory.TrimEnd('/') + "/" + fileName;

            StartOperation("FTP dosya indirme", _ftpStatusLabel, () =>
            {
                byte[] data = _ftpClient.DownloadFile(fileName);

                if (_cancelRequested)
                    return () => { };

                if (data.Length == 0)
                    throw new Exception("Dosya indirilemedi veya bos.");

                FileSystemManager.WriteBytes(targetPath, data);

                return () =>
                {
                    if (_ftpStatusLabel != null)
                        _ftpStatusLabel.Text = $"Indirildi: {targetPath} ({data.Length} bayt)";
                };
            });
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

            string url = _crawlUrlInput.Text.Trim();

            _crawlResultsBox.Clear();

            StartOperation("Web taramasi", _crawlStatusLabel, () =>
            {
                List<CrawlResult> results = WebCrawler.Crawl(url, maxPages: 5);

                if (_cancelRequested)
                    return () => { };

                return () =>
                {
                    if (_crawlResultsBox != null)
                    {
                        _crawlResultsBox.Clear();
                        foreach (CrawlResult result in results)
                            _crawlResultsBox.AddItem($"[{result.StatusCode}] {result.Url} ({result.Links.Count} link)");
                    }

                    if (_crawlStatusLabel != null)
                        _crawlStatusLabel.Text = $"{results.Count} sayfa tarandi.";
                };
            });
        }

        public override void Close()
        {
            _closing = true;
            _cancelRequested = true;

            if (!_operationRunning)
                _ftpClient.Dispose();
        }
    }
}