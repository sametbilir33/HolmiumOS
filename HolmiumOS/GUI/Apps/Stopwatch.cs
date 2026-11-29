using System;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class Stopwatch : AppBase
    {
        private Label? _timeLabel;
        private Button? _startStopBtn;
        private bool _running;
        private DateTime _startTime;
        private TimeSpan _elapsed = TimeSpan.Zero;

        public Stopwatch() : base("Kronometre")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Kronometre";

            _timeLabel = new Label("00:00:00", 90, 28);
            Window.AddControl(_timeLabel);

            _startStopBtn = new Button("Baslat", 24, 72, 110, 34);
            _startStopBtn.ClickAction = Toggle;
            Window.AddControl(_startStopBtn);

            var resetBtn = new Button("Sifirla", 146, 72, 110, 34);
            resetBtn.ClickAction = Reset;
            Window.AddControl(resetBtn);

            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void Toggle()
        {
            if (_running)
            {
                _elapsed += DateTime.Now - _startTime;
                _running = false;
                if (_startStopBtn != null)
                    _startStopBtn.Text = "Baslat";
            }
            else
            {
                _startTime = DateTime.Now;
                _running = true;
                if (_startStopBtn != null)
                    _startStopBtn.Text = "Durdur";
            }

            UpdateDisplay();
            Init.MarkSceneDirty();
        }

        private void Reset()
        {
            _running = false;
            _elapsed = TimeSpan.Zero;
            if (_startStopBtn != null)
                _startStopBtn.Text = "Baslat";
            UpdateDisplay();
            Init.MarkSceneDirty();
        }

        public void UpdateDisplay()
        {
            if (_timeLabel == null)
                return;

            TimeSpan total = _running ? _elapsed + (DateTime.Now - _startTime) : _elapsed;
            string formatted = $"{(int)total.TotalHours:D2}:{total.Minutes:D2}:{total.Seconds:D2}";
            if (_timeLabel.Text != formatted)
            {
                _timeLabel.Text = formatted;
                Init.MarkSceneDirty();
            }
        }
    }
}
