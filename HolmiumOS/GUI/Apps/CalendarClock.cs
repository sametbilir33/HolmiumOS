using System;
using System.Globalization;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class CalendarClock : AppBase
    {
        private Label? _clockTitleLabel;
        private Label? _timeLabel;
        private Label? _dateLabel;
        private Label? _selectedLabel;
        private Button? _prevMonthButton;
        private Button? _nextMonthButton;
        private Button? _todayButton;
        private Button? _goToDateButton;
        private Button? _refreshClockButton;
        private CalendarControl? _calendar;

        public CalendarClock() : base("Sistem Saat ve Takvimi")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Sistem Saat ve Takvimi";

            var menuBar = new MenuBar(0, 0, 720, 26);

            var takvimMenu = new MenuItem("Takvim");
            takvimMenu.Add(new MenuItem("Saati Yenile", UpdateClock));
            takvimMenu.Add(new MenuItem("Bugune Git", GoToCurrentDate));
            takvimMenu.Add(MenuItem.Separator());
            takvimMenu.Add(new MenuItem("Kapat", () => AppManager.Close(this)));

            var gezintiMenu = new MenuItem("Gezinti");
            gezintiMenu.Add(new MenuItem("Onceki Ay", PreviousMonth));
            gezintiMenu.Add(new MenuItem("Sonraki Ay", NextMonth));
            gezintiMenu.Add(new MenuItem("Tarihe Git...", PromptGoToDate));

            menuBar.AddMenu(takvimMenu);
            menuBar.AddMenu(gezintiMenu);
            Window.SetMenuBar(menuBar);

            // Sol Panel: Saat ve Tarih Bilgisi
            _clockTitleLabel = new Label("Sistem Saati", 16, 16);
            _timeLabel = new Label("--:--:--", 16, 48);
            _dateLabel = new Label("--/--/----", 16, 82);
            _selectedLabel = new Label("Secili: --/--/----", 16, 122);

            _prevMonthButton = new Button("< Onceki Ay", 16, 165, 102, 34);
            _prevMonthButton.ClickAction = PreviousMonth;

            _nextMonthButton = new Button("Sonraki Ay >", 124, 165, 102, 34);
            _nextMonthButton.ClickAction = NextMonth;

            _todayButton = new Button("Bugun", 16, 206, 102, 34);
            _todayButton.ClickAction = GoToCurrentDate;

            _goToDateButton = new Button("Tarihe Git", 124, 206, 102, 34);
            _goToDateButton.ClickAction = PromptGoToDate;

            _refreshClockButton = new Button("Saati Guncelle", 16, 248, 210, 34);
            _refreshClockButton.ClickAction = UpdateClock;

            // Sag Panel: Aylik Takvim Kontrolu
            _calendar = new CalendarControl(242, 14, 420, 330);
            _calendar.DateSelected = OnCalendarDateSelected;
            _calendar.DisplayMonthChanged = () => Init.MarkSceneDirty();

            Window.AddControl(_clockTitleLabel);
            Window.AddControl(_timeLabel);
            Window.AddControl(_dateLabel);
            Window.AddControl(_selectedLabel);
            Window.AddControl(_prevMonthButton);
            Window.AddControl(_nextMonthButton);
            Window.AddControl(_todayButton);
            Window.AddControl(_goToDateButton);
            Window.AddControl(_refreshClockButton);
            Window.AddControl(_calendar);

            UpdateClock();
            GoToCurrentDate();
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        public void RefreshClock()
        {
            UpdateClock();
        }

        private void PreviousMonth()
        {
            if (_calendar != null && _calendar.DisplayYear <= 1 && _calendar.DisplayMonth <= 1)
            {
                SendNotification("Takvim", "En bas burasi! 0001 yilindan onceye gidilemez.", NotificationType.Warning);
                return;
            }
            _calendar?.PreviousMonth();
        }

        private void NextMonth()
        {
            if (_calendar != null && _calendar.DisplayYear >= 9999 && _calendar.DisplayMonth >= 12)
            {
                SendNotification("Takvim", "En son burasi! 9999 yilindan sonrasina gidilemez.", NotificationType.Warning);
                return;
            }
            _calendar?.NextMonth();
        }

        private void GoToCurrentDate()
        {
            DateTime now = DateTime.Now;
            UpdateClock();
            _calendar?.GoToDate(now.Date);
            UpdateSelectedLabel(now.Date);
        }

        private void PromptGoToDate()
        {
            DateTime current = _calendar?.SelectedDate ?? DateTime.Today;
            string defaultInput = $"{current.Day:D2}/{current.Month:D2}/{current.Year:D4}";

            AppManager.Run(new MessageBox(
                title: "Tarihe Git",
                message: "Tarih girin (GG/AA/YYYY veya YYYY-AA-GG):",
                showInput: true,
                defaultInput: defaultInput,
                confirmBtnText: "Git",
                cancelBtnText: "Iptal",
                onConfirm: (input) =>
                {
                    if (string.IsNullOrWhiteSpace(input))
                        return;

                    string trimmed = input.Trim();
                    string[] formats =
                    {
                        "dd/MM/yyyy", "d/M/yyyy",
                        "dd.MM.yyyy", "d.M.yyyy",
                        "yyyy-MM-dd", "yyyy/MM/dd"
                    };

                    if (DateTime.TryParseExact(
                        trimmed,
                        formats,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out DateTime parsed))
                    {
                        _calendar?.GoToDate(parsed);
                        UpdateSelectedLabel(parsed);
                        Init.MarkSceneDirty();
                    }
                    else
                    {
                        AppManager.Run(new MessageBox(
                            title: "Gecersiz Tarih",
                            message: "Lutfen GG/AA/YYYY veya YYYY-AA-GG formatinda gecerli bir tarih girin.",
                            showInput: false,
                            confirmBtnText: "Tamam",
                            cancelBtnText: "Kapat"
                        ));
                    }
                }
            ));
        }

        private void OnCalendarDateSelected(DateTime date)
        {
            UpdateSelectedLabel(date);
            Init.MarkSceneDirty();
        }

        private void UpdateSelectedLabel(DateTime date)
        {
            if (_selectedLabel != null)
                _selectedLabel.Text = $"Secili: {date.Day:D2}/{date.Month:D2}/{date.Year:D4}";
        }

        private void UpdateClock()
        {
            if (_dateLabel == null || _timeLabel == null)
                return;

            DateTime now = DateTime.Now;

            _timeLabel.Text = $"{now.Hour:D2}:{now.Minute:D2}:{now.Second:D2}";
            _dateLabel.Text = $"{now.Day:D2}/{now.Month:D2}/{now.Year:D4}";
            Init.MarkSceneDirty();
        }

        public override void Close()
        {
            _calendar = null;
        }
    }
}