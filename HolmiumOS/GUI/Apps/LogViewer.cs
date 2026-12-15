using System;
using System.Collections.Generic;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Messaging;
using HolmiumOS.Messaging.Logging;

namespace HolmiumOS.GUI.Apps
{
    public class LogViewer : AppBase
    {
        private TabControl? _tabs;

        private ListView? _logList;
        private ListView? _messageList;

        private TextBox? _logSearch;
        private TextBox? _messageSearch;

        private ComboBox? _logFilter;
        private ComboBox? _messageFilter;

        private Label? _logStatus;
        private Label? _messageStatus;
        private Label? _logDetails;
        private Label? _messageDetails;

        private readonly List<LogEntry> _visibleLogs = new List<LogEntry>();
        private readonly List<SystemMessage> _visibleMessages = new List<SystemMessage>();

        public LogViewer() : base("Günlük Görüntüleyici")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Günlük Görüntüleyici";

            _tabs = new TabControl(10, 10, 700, 470);

            TabPage logsPage = _tabs.AddTab("System Logs", false);
            TabPage messagesPage = _tabs.AddTab("Message History", false);

            CreateLogsPage(logsPage);
            CreateMessagesPage(messagesPage);

            _tabs.SelectedIndexChanged = index =>
            {
                if (index == 0)
                    RefreshLogs();
                else
                    RefreshMessages();
            };

            Window.AddControl(_tabs);

            RefreshLogs();
            RefreshMessages();
        }

        private void CreateLogsPage(TabPage page)
        {
            _logSearch = new TextBox(8, 8, 320, 32) { MaxLength = 128 };
            _logFilter = new ComboBox(336, 8, 125);
            _logFilter.Items.AddRange(new List<string> { "All", "Info", "Warning", "Error", "Debug" });

            var refreshButton = new Button("Yenile", 468, 8, 85, 32);
            var clearButton = new Button("Temizle", 560, 8, 85, 32);

            _logStatus = new Label("Hazır", 8, 46);
            _logList = new ListView(8, 70, 680, 260);
            _logList.Columns.AddRange(new List<string> { "Time (UTC)", "Level", "Source", "Message" });
            _logDetails = new Label("Bir kayıt seçerek ayrıntılarını görüntüleyin.", 8, 344);

            _logSearch.TextChanged = _ => RefreshLogs();
            _logFilter.OnSelectedIndexChanged = _ => RefreshLogs();
            refreshButton.ClickAction = RefreshLogs;
            clearButton.ClickAction = () =>
            {
                LogManager.Clear();
                RefreshLogs();
            };

            _logList.OnSelectedIndexChanged = (index, row) =>
            {
                if (index < 0 || index >= _visibleLogs.Count)
                    return;

                LogEntry entry = _visibleLogs[index];
                _logDetails!.Text = entry.Timestamp.ToString("HH:mm:ss") + " UTC | " + entry.Level + " | " + entry.Source + " | " + Truncate(entry.Message, 100);
                Init.MarkSceneDirty();
            };

            page.AddControl(_logSearch);
            page.AddControl(_logFilter);
            page.AddControl(refreshButton);
            page.AddControl(clearButton);
            page.AddControl(_logStatus);
            page.AddControl(_logList);
            page.AddControl(_logDetails);
        }

        private void CreateMessagesPage(TabPage page)
        {
            _messageSearch = new TextBox(8, 8, 320, 32) { MaxLength = 128 };
            _messageFilter = new ComboBox(336, 8, 125);
            _messageFilter.Items.AddRange(new List<string> { "All", "Info", "Warning", "Error", "Debug", "Custom" });

            var refreshButton = new Button("Yenile", 468, 8, 85, 32);
            var clearButton = new Button("Temizle", 560, 8, 85, 32);

            _messageStatus = new Label("Hazır", 8, 46);
            _messageList = new ListView(8, 70, 680, 260);
            _messageList.Columns.AddRange(new List<string> { "Time (UTC)", "Type", "Source", "Content" });
            _messageDetails = new Label("Bir mesaj seçerek ayrıntılarını görüntüleyin.", 8, 344);

            _messageSearch.TextChanged = _ => RefreshMessages();
            _messageFilter.OnSelectedIndexChanged = _ => RefreshMessages();
            refreshButton.ClickAction = RefreshMessages;
            clearButton.ClickAction = () =>
            {
                MessageHistory.Clear();
                RefreshMessages();
            };

            _messageList.OnSelectedIndexChanged = (index, row) =>
            {
                if (index < 0 || index >= _visibleMessages.Count)
                    return;

                SystemMessage message = _visibleMessages[index];
                _messageDetails!.Text = message.Timestamp.ToString("HH:mm:ss") + " UTC | " + message.Type + " | " + message.Source + " | " + Truncate(message.Content, 100);
                Init.MarkSceneDirty();
            };

            page.AddControl(_messageSearch);
            page.AddControl(_messageFilter);
            page.AddControl(refreshButton);
            page.AddControl(clearButton);
            page.AddControl(_messageStatus);
            page.AddControl(_messageList);
            page.AddControl(_messageDetails);
        }

        private void RefreshLogs()
        {
            if (_logList == null || _logStatus == null)
                return;

            _visibleLogs.Clear();
            _logList.Clear();

            string search = (_logSearch?.Text ?? "").Trim();
            int filter = _logFilter?.SelectedIndex ?? 0;

            foreach (LogEntry entry in LogManager.GetLogs())
            {
                if (filter > 0 && !string.Equals(entry.Level.ToString(), _logFilter!.Items[filter], StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!Matches(search, entry.Timestamp.ToString("HH:mm:ss"), entry.Level.ToString(), entry.Source, entry.Message))
                    continue;

                _visibleLogs.Add(entry);
                _logList.AddRow(entry.Timestamp.ToString("HH:mm:ss"), entry.Level.ToString(), entry.Source, Truncate(entry.Message, 70));
            }

            _logStatus.Text = _visibleLogs.Count + " kayıt gösteriliyor.";
            if (_logDetails != null)
                _logDetails.Text = "Bir kayıt seçerek ayrıntılarını görüntüleyin.";

            Init.MarkSceneDirty();
        }

        private void RefreshMessages()
        {
            if (_messageList == null || _messageStatus == null)
                return;

            _visibleMessages.Clear();
            _messageList.Clear();

            string search = (_messageSearch?.Text ?? "").Trim();
            int filter = _messageFilter?.SelectedIndex ?? 0;

            foreach (SystemMessage message in MessageHistory.GetMessages())
            {
                if (filter > 0 && !string.Equals(message.Type.ToString(), _messageFilter!.Items[filter], StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!Matches(search, message.Timestamp.ToString("HH:mm:ss"), message.Type.ToString(), message.Source, message.Content))
                    continue;

                _visibleMessages.Add(message);
                _messageList.AddRow(message.Timestamp.ToString("HH:mm:ss"), message.Type.ToString(), message.Source, Truncate(message.Content, 70));
            }

            _messageStatus.Text = _visibleMessages.Count + " mesaj gösteriliyor.";
            if (_messageDetails != null)
                _messageDetails.Text = "Bir mesaj seçerek ayrıntılarını görüntüleyin.";

            Init.MarkSceneDirty();
        }

        private static bool Matches(string search, string timestamp, string type, string source, string content)
        {
            if (string.IsNullOrEmpty(search))
                return true;

            return timestamp.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   type.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   source.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   content.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string Truncate(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
                return value ?? "";

            return value.Substring(0, maxLength - 3) + "...";
        }
    }
}