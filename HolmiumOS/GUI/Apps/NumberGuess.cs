using System.Security.Cryptography;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class NumberGuess : AppBase
    {
        private int _target, _attempts, _min = 1, _max = 100;
        private bool _gameFinished;
        private TextBox? _input;
        private Label? _hintLabel, _rangeLabel, _attemptsLabel;
        private readonly HashSet<int> _guesses = new HashSet<int>();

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

            var guessBtn = new Button("Tahmin Et", 168, 70, 100, 30)
            {
                ClickAction = CheckGuess
            };
            Window.AddControl(guessBtn);

            _attemptsLabel = new Label("Deneme: 0", 16, 110);
            Window.AddControl(_attemptsLabel);

            var newBtn = new Button("Yeni Oyun", 16, 150, 252, 30)
            {
                ClickAction = StartNewGame
            };
            Window.AddControl(newBtn);

            StartNewGame();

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
            _guesses.Clear();

            if (_input != null) _input.Text = "";
            if (_hintLabel != null) _hintLabel.Text = "Yeni oyun basladi!";
            if (_attemptsLabel != null) _attemptsLabel.Text = "Deneme: 0";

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

            if (_attemptsLabel != null) _attemptsLabel.Text = $"Deneme: {_attempts}";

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
                _hintLabel.Text = $"TEBRIKLER! {_attempts} denemede bildin!";
            }

            UpdateRange();
            Init.MarkSceneDirty();
        }

        private void UpdateRange()
        {
            if (_rangeLabel != null) _rangeLabel.Text = $"Aralik: [{_min},{_max}]";
        }
    }
}
