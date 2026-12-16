using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class Spreadsheet : AppBase
    {
        private const int Rows = 6;
        private const int Cols = 5;
        private const int CellW = 84;
        private const int CellH = 28;
        private const int GridX = 42;
        private const int GridY = 76;

        private readonly string[,] _raw = new string[Rows, Cols];
        private readonly Button[,] _cells = new Button[Rows, Cols];
        private TextBox? _formulaBox;
        private Label? _selectedLabel;
        private int _selRow = 0;
        private int _selCol = 0;

        public Spreadsheet() : base("Tablo (Excel)")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Holmium Tablo (Excel)";

            _selectedLabel = new Label("A1:", 12, 16);
            Window.AddControl(_selectedLabel);

            _formulaBox = new TextBox(54, 12, 240, 28);
            Window.AddControl(_formulaBox);

            var applyBtn = new Button("Uygula", 302, 12, 76, 28)
            {
                ClickAction = ApplyFormula
            };
            Window.AddControl(applyBtn);

            var clearBtn = new Button("Temizle", 386, 12, 76, 28)
            {
                ClickAction = ClearAll
            };
            Window.AddControl(clearBtn);

            for (int c = 0; c < Cols; c++)
            {
                char colChar = (char)('A' + c);
                Window.AddControl(new Label(colChar.ToString(), GridX + c * CellW + CellW / 2 - 4, GridY - 22));
            }

            for (int r = 0; r < Rows; r++)
            {
                Window.AddControl(new Label((r + 1).ToString(), 16, GridY + r * CellH + 6));
                for (int c = 0; c < Cols; c++)
                {
                    _raw[r, c] = "";
                    int rr = r;
                    int cc = c;
                    var cellBtn = new Button("", GridX + c * CellW, GridY + r * CellH, CellW - 2, CellH - 2)
                    {
                        ClickAction = () => SelectCell(rr, cc)
                    };
                    _cells[r, c] = cellBtn;
                    Window.AddControl(cellBtn);
                }
            }

            SelectCell(0, 0);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void SelectCell(int r, int c)
        {
            _selRow = r;
            _selCol = c;
            if (_selectedLabel != null)
                _selectedLabel.Text = $"{(char)('A' + c)}{r + 1}:";
            if (_formulaBox != null)
                _formulaBox.Text = _raw[r, c];
            Init.MarkSceneDirty();
        }

        private void ApplyFormula()
        {
            if (_formulaBox == null)
                return;

            _raw[_selRow, _selCol] = _formulaBox.Text ?? "";
            Recalculate();
        }

        private void ClearAll()
        {
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    _raw[r, c] = "";

            if (_formulaBox != null)
                _formulaBox.Text = "";

            Recalculate();
        }

        private void Recalculate()
        {
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    string val = EvaluateCell(r, c, 0);
                    _cells[r, c].Text = val.Length > 10 ? val.Substring(0, 10) : val;
                }
            }
            Init.MarkSceneDirty();
        }

        private string EvaluateCell(int r, int c, int depth)
        {
            if (depth > 8) return "#ERR";
            string raw = _raw[r, c];
            if (string.IsNullOrEmpty(raw) || !raw.StartsWith("="))
                return raw;

            string expr = raw.Substring(1).Trim().ToUpperInvariant();
            if (expr.StartsWith("SUM(") && expr.EndsWith(")"))
            {
                string inner = expr.Substring(4, expr.Length - 5);
                string[] parts = inner.Split(':');
                if (parts.Length == 2 && TryParseRef(parts[0], out int r1, out int c1) && TryParseRef(parts[1], out int r2, out int c2))
                {
                    double sum = 0;
                    for (int rr = Math.Min(r1, r2); rr <= Math.Max(r1, r2); rr++)
                        for (int cc = Math.Min(c1, c2); cc <= Math.Max(c1, c2); cc++)
                            if (double.TryParse(EvaluateCell(rr, cc, depth + 1), out double v))
                                sum += v;
                    return sum.ToString();
                }
            }

            try
            {
                string resolved = ResolveCellReferences(expr, depth + 1);
                double result = Calculator.Evaluate(resolved);
                return result.ToString();
            }
            catch
            {
                return "#ERR";
            }
        }

        private string ResolveCellReferences(string expr, int depth)
        {
            var sb = new global::System.Text.StringBuilder();
            int i = 0;
            while (i < expr.Length)
            {
                if (i + 1 < expr.Length && char.IsLetter(expr[i]) && char.IsDigit(expr[i + 1]))
                {
                    int start = i;
                    i++;
                    while (i < expr.Length && char.IsDigit(expr[i])) i++;
                    string token = expr.Substring(start, i - start);
                    if (TryParseRef(token, out int rr, out int cc))
                    {
                        string v = EvaluateCell(rr, cc, depth);
                        sb.Append(double.TryParse(v, out double d) ? d.ToString() : "0");
                    }
                    else
                    {
                        sb.Append(token);
                    }
                }
                else
                {
                    sb.Append(expr[i]);
                    i++;
                }
            }
            return sb.ToString();
        }

        private double ResolveOperand(string token, int depth)
        {
            if (TryParseRef(token, out int r, out int c))
            {
                string v = EvaluateCell(r, c, depth);
                return double.TryParse(v, out double d) ? d : 0;
            }
            return double.TryParse(token, out double num) ? num : 0;
        }

        private static bool TryParseRef(string s, out int row, out int col)
        {
            row = -1;
            col = -1;
            if (string.IsNullOrEmpty(s) || s.Length < 2)
                return false;

            col = s[0] - 'A';
            if (col < 0 || col >= Cols)
                return false;

            if (!int.TryParse(s.Substring(1), out int r1Based))
                return false;

            row = r1Based - 1;
            return row >= 0 && row < Rows;
        }
    }
}
