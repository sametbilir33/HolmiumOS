using System;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class NumberGuess : AppBase
    {
        private readonly Random _rng = new Random();
        private int _target;
        private int _attempts;
        private TextBox? _input;
        private Label? _hintLabel;

        public NumberGuess() : base("Sayi Tahmin")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Sayi Tahmin (1-100)";

            _hintLabel = new Label("1 ile 100 arasi bir sayi tuttum!", 16, 18);
            Window.AddControl(_hintLabel);

            _input = new TextBox(16, 52, 140, 30);
            Window.AddControl(_input);

            var guessBtn = new Button("Tahmin Et", 168, 52, 100, 30);
            guessBtn.ClickAction = CheckGuess;
            Window.AddControl(guessBtn);

            var newBtn = new Button("Yeni Oyun", 16, 94, 252, 30);
            newBtn.ClickAction = StartNewGame;
            Window.AddControl(newBtn);

            StartNewGame();
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void StartNewGame()
        {
            _target = _rng.Next(1, 101);
            _attempts = 0;
            if (_input != null)
                _input.Text = "";
            if (_hintLabel != null)
                _hintLabel.Text = "1 ile 100 arasi bir sayi tuttum!";
            Init.MarkSceneDirty();
        }

        private void CheckGuess()
        {
            if (_input == null || _hintLabel == null)
                return;

            if (!int.TryParse(_input.Text, out int guess))
            {
                _hintLabel.Text = "Lutfen gecerli bir sayi gir!";
                Init.MarkSceneDirty();
                return;
            }

            _attempts++;
            if (guess < _target)
                _hintLabel.Text = $"Daha BUYUK! (Deneme: {_attempts})";
            else if (guess > _target)
                _hintLabel.Text = $"Daha KUCUK! (Deneme: {_attempts})";
            else
                _hintLabel.Text = $"Tebrikler! {_attempts} denemede bildin!";

            Init.MarkSceneDirty();
        }
    }
}
