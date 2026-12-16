using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class Stopwatch : AppBase
    {
        private Label? _timeLabel;
        private Button? _startStopBtn;
        private ListBox? _lapsList;
        private bool _running;
        private DateTime _startTime;
        private TimeSpan _elapsed = TimeSpan.Zero;
        private TimeSpan _lastLapTime = TimeSpan.Zero;
        private int _lapCount;

        public Stopwatch() : base("Kronometre")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Kronometre";

            _timeLabel = new Label("00:00:00.00", 18, 24);
            Window.AddControl(_timeLabel);

            _startStopBtn = new Button("Baslat", 16, 68, 96, 34)
            {
                ClickAction = Toggle
            };
            Window.AddControl(_startStopBtn);

            var resetBtn = new Button("Sifirla", 120, 68, 96, 34)
            {
                ClickAction = Reset
            };
            Window.AddControl(resetBtn);

            var lapBtn = new Button("Tur", 224, 68, 76, 34)
            {
                ClickAction = RecordLap
            };
            Window.AddControl(lapBtn);

            _lapsList = new ListBox(16, 114, 284, 210);
            Window.AddControl(_lapsList);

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
            _lastLapTime = TimeSpan.Zero;
            _lapCount = 0;
            _lapsList?.Clear();
            if (_startStopBtn != null)
                _startStopBtn.Text = "Baslat";
            UpdateDisplay();
            Init.MarkSceneDirty();
        }

        private void RecordLap()
        {
            if (!_running)
                return;

            TimeSpan total = _elapsed + (DateTime.Now - _startTime);
            TimeSpan split = total - _lastLapTime;
            _lastLapTime = total;
            _lapCount++;
            _lapsList?.AddItem($"Tur {_lapCount:D2}  {FormatTime(total)}  (+{FormatTime(split)})");
            Init.MarkSceneDirty();
        }

        private long _lastUpdateMs;

        public override void Update()
        {
            if (!_running)
                return;

            long now = Environment.TickCount64;
            if (now - _lastUpdateMs >= 10)
            {
                _lastUpdateMs = now;
                UpdateDisplay();
            }
        }

        public void UpdateDisplay()
        {
            if (_timeLabel == null)
                return;

            TimeSpan total = _running ? _elapsed + (DateTime.Now - _startTime) : _elapsed;
            string formatted = FormatTime(total);
            if (_timeLabel.Text != formatted)
            {
                _timeLabel.Text = formatted;
                Init.MarkSceneDirty();
            }
        }

        private static string FormatTime(TimeSpan total)
        {
            int centiseconds = total.Milliseconds / 10;
            return $"{(int)total.TotalHours:D2}:{total.Minutes:D2}:{total.Seconds:D2}.{centiseconds:D2}";
        }
    }
}
