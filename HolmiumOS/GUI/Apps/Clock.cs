using System;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class Clock : AppBase
    {
        private static readonly string[] DayNames =
        {
            "Pazar", "Pazartesi", "Sali", "Carsamba", "Persembe", "Cuma", "Cumartesi"
        };

        private Label? _timeLabel;
        private Label? _dateLabel;
        private Label? _dayLabel;

        public Clock() : base("Saat")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Saat";
            _timeLabel = new Label("--:--:--", 20, 24);
            _dateLabel = new Label("--/--/----", 20, 66);
            _dayLabel = new Label("", 20, 108);

            Window.AddControl(_timeLabel);
            Window.AddControl(_dateLabel);
            Window.AddControl(_dayLabel);

            RefreshClock();
            Window.UpdateSize();
        }

        private int _lastSecond = -1;

        public override void Update()
        {
            int sec = DateTime.Now.Second;
            if (sec != _lastSecond)
            {
                _lastSecond = sec;
                RefreshClock();
            }
        }

        public void RefreshClock()
        {
            if (_timeLabel == null || _dateLabel == null || _dayLabel == null)
                return;

            DateTime now = DateTime.Now;
            _timeLabel.Text = $"{now.Hour:D2}:{now.Minute:D2}:{now.Second:D2}";
            _dateLabel.Text = $"{now.Day:D2}/{now.Month:D2}/{now.Year:D4}";
            _dayLabel.Text = DayNames[(int)now.DayOfWeek];
            Init.MarkSceneDirty();
        }
    }
}
