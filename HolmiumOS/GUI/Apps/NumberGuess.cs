using System.Security.Cryptography;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class NumberGuess : AppBase
    {
        private int _target, _attempts, _min = 1, _max = 100;
        private int _pendingScore;
        private bool _gameFinished;
        private TextBox? _input, _nameInput;
        private Label? _hintLabel, _rangeLabel, _leaderboardLabel, _nameLabel;
        private readonly HashSet<int> _guesses = new HashSet<int>();
        private static readonly List<ScoreEntry> _leaderboard = new List<ScoreEntry>();

        private class ScoreEntry
        {
            public string Name;
            public int Attempts;

            public ScoreEntry(string name, int attempts)
            {
                Name = name;
                Attempts = attempts;
            }
        }

        public NumberGuess() : base("Sayi Tahmin") { }

        public override void Load()
        {
            if (Window == null) return;

            Window.Title = "Sayi Tahmin (1-100)";

            _hintLabel = new Label("1 ile 100 arasi bir sayi tuttum!", 16, 18);
            Window.AddControl(_hintLabel);

            _rangeLabel = new Label("Aralik: [1,100]", 16, 42);
            Window.AddControl(_rangeLabel);

            _input = new TextBox(16, 70, 140, 30);
            Window.AddControl(_input);

            var guessBtn = new Button("Tahmin Et", 168, 70, 100, 30);
            guessBtn.ClickAction = CheckGuess;
            Window.AddControl(guessBtn);

            var newBtn = new Button("Yeni Oyun", 16, 110, 252, 30);
            newBtn.ClickAction = StartNewGame;
            Window.AddControl(newBtn);

            _nameLabel = new Label("Kazandiginda ismini yaz:", 16, 155);
            Window.AddControl(_nameLabel);

            _nameInput = new TextBox(16, 180, 140, 30);
            Window.AddControl(_nameInput);

            var saveBtn = new Button("Skoru Kaydet", 168, 180, 100, 30);
            saveBtn.ClickAction = SaveScore;
            Window.AddControl(saveBtn);

            _leaderboardLabel = new Label("ARCADE LEADERBOARD", 16, 225);
            Window.AddControl(_leaderboardLabel);

            StartNewGame();
            UpdateLeaderboard();

            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void StartNewGame()
        {
            _target = RandomNumberGenerator.GetInt32(1, 101);
            _attempts = 0;
            _min = 1;
            _max = 100;
            _gameFinished = false;
            _pendingScore = 0;
            _guesses.Clear();

            if (_input != null) _input.Text = "";
            if (_nameInput != null) _nameInput.Text = "";
            if (_hintLabel != null) _hintLabel.Text = "Yeni oyun basladi!";
            if (_nameLabel != null) _nameLabel.Text = "Kazandiginda ismini yaz:";

            UpdateRange();
            Init.MarkSceneDirty();
        }

        private void CheckGuess()
        {
            if (_input == null || _hintLabel == null) return;

            if (_gameFinished)
            {
                _hintLabel.Text = "Yeni oyun baslatmalisin!";
                _input.Text = "";
                Init.MarkSceneDirty();
                return;
            }

            if (!int.TryParse(_input.Text, out int guess))
            {
                _hintLabel.Text = "Gecerli bir sayi gir!";
                _input.Text = "";
                Init.MarkSceneDirty();
                return;
            }

            _input.Text = "";

            if (guess < _min || guess > _max)
            {
                _hintLabel.Text = $"Sayi [{_min},{_max}] araliginda olmali!";
                Init.MarkSceneDirty();
                return;
            }

            if (_guesses.Contains(guess))
            {
                _hintLabel.Text = "Bu sayiyi zaten denedin!";
                Init.MarkSceneDirty();
                return;
            }

            _guesses.Add(guess);
            _attempts++;

            if (guess < _target)
            {
                _min = guess + 1;
                _hintLabel.Text = "Daha BUYUK!";
            }
            else if (guess > _target)
            {
                _max = guess - 1;
                _hintLabel.Text = "Daha KUCUK!";
            }
            else
            {
                _gameFinished = true;
                _pendingScore = _attempts;
                _hintLabel.Text = $"TEBRIKLER! {_attempts} denemede bildin!";
                if (_nameLabel != null) _nameLabel.Text = "Ismini gir ve skorunu kaydet!";
            }

            UpdateRange();
            Init.MarkSceneDirty();
        }

        private void SaveScore()
        {
            if (!_gameFinished || _pendingScore <= 0)
            {
                if (_hintLabel != null) _hintLabel.Text = "Once oyunu kazanmalisin!";
                Init.MarkSceneDirty();
                return;
            }

            if (_nameInput == null) return;

            string name = _nameInput.Text.Trim().ToUpperInvariant();

            if (name.Length == 0)
            {
                if (_hintLabel != null) _hintLabel.Text = "Lutfen bir isim gir!";
                Init.MarkSceneDirty();
                return;
            }

            if (name.Length > 3) name = name.Substring(0, 3);

            int previousFirst = _leaderboard.Count > 0 ? _leaderboard[0].Attempts : int.MaxValue;
            int previousTopThree = _leaderboard.Count >= 3 ? _leaderboard[2].Attempts : int.MaxValue;

            _leaderboard.Add(new ScoreEntry(name, _pendingScore));
            _leaderboard.Sort((a, b) => a.Attempts.CompareTo(b.Attempts));

            bool newRecord = _leaderboard[0].Name == name && _leaderboard[0].Attempts == _pendingScore && _pendingScore < previousFirst;
            bool newTopThree = _leaderboard.IndexOf(_leaderboard.Find(x => x.Name == name && x.Attempts == _pendingScore)!) < 3 && _pendingScore < previousTopThree;

            if (_leaderboard.Count > 10) _leaderboard.RemoveAt(_leaderboard.Count - 1);

            _pendingScore = 0;
            _nameInput.Text = "";

            if (_hintLabel != null)
                _hintLabel.Text = newRecord ? "NEW RECORD!" : newTopThree ? "NEW HIGH SCORE!" : $"{name} skoru kaydedildi!";

            if (_nameLabel != null) _nameLabel.Text = "Skor kaydedildi!";
            UpdateLeaderboard();
            Init.MarkSceneDirty();
        }

        private void UpdateRange()
        {
            if (_rangeLabel != null) _rangeLabel.Text = $"Aralik: [{_min},{_max}]";
        }

        private void UpdateLeaderboard()
        {
            if (_leaderboardLabel == null) return;

            string text = "ARCADE LEADERBOARD";

            if (_leaderboard.Count == 0)
            {
                text += "\nHenuz kayit yok.";
            }
            else
            {
                for (int i = 0; i < _leaderboard.Count; i++)
                {
                    string rank = i == 0 ? "1ST" : i == 1 ? "2ND" : i == 2 ? "3RD" : $"{i + 1}.";
                    text += $"\n{rank}  {_leaderboard[i].Name} - {_leaderboard[i].Attempts}";
                }
            }

            _leaderboardLabel.Text = text;
        }
    }
}