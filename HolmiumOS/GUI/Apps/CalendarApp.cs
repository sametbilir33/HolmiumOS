using System.Globalization;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class CalendarApp : AppBase
    {
        private Label? _selectedLabel;
        private Button? _prevMonthButton;
        private Button? _nextMonthButton;
        private Button? _todayButton;
        private Button? _goToDateButton;
        private CalendarControl? _calendar;

        public CalendarApp() : base("Takvim")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Takvim";

            var menuBar = new MenuBar(0, 0, 460, 26);

            var takvimMenu = new MenuItem("Takvim");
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

            _selectedLabel = new Label("Secili: --/--/----", 16, 14);

            _prevMonthButton = new Button("< Onceki Ay", 16, 48, 102, 34)
            {
                ClickAction = PreviousMonth
            };

            _nextMonthButton = new Button("Sonraki Ay >", 124, 48, 102, 34)
            {
                ClickAction = NextMonth
            };

            _todayButton = new Button("Bugun", 16, 90, 102, 34)
            {
                ClickAction = GoToCurrentDate
            };

            _goToDateButton = new Button("Tarihe Git", 124, 90, 102, 34)
            {
                ClickAction = PromptGoToDate
            };

            _calendar = new CalendarControl(16, 136, 420, 330)
            {
                DateSelected = OnCalendarDateSelected,
                DisplayMonthChanged = () => Init.MarkSceneDirty()
            };

            Window.AddControl(_selectedLabel);
            Window.AddControl(_prevMonthButton);
            Window.AddControl(_nextMonthButton);
            Window.AddControl(_todayButton);
            Window.AddControl(_goToDateButton);
            Window.AddControl(_calendar);

            GoToCurrentDate();
            Window.UpdateSize();
            Init.MarkSceneDirty();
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
                    [
                        "dd/MM/yyyy", "d/M/yyyy",
                        "dd.MM.yyyy", "d.M.yyyy",
                        "yyyy-MM-dd", "yyyy/MM/dd"
                    ];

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

        public override void Close()
        {
            _calendar = null;
        }
    }
}