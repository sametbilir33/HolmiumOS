using HolmiumOS.Drivers.ELF;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Messaging.Logging;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
	public class ElfRunner : AppBase
	{
		private const int TabX = 12;
		private const int TabY = 12;
		private const int TabWidth = 510;
		private const int TabHeight = 390;
		private const int PaddingX = 14;
		private const int LineHeight = 24;

		private TabControl? _tabs;
		private TextBox? _pathBox;
		private TextBox? _argsBox;
		private Label? _statusLabel;
		private Label? _exitCodeLabel;
		private Label? _errorLabel;
		private Label? _outputLabel;
		private Label? _logsLabel;

		private string _lastPath = "";
		private int _lastExitCode = -1;
		private string _lastError = "-";
		private string _lastOutput = "(Cikti yok)";

		public ElfRunner() : base("ELF Yukleyici")
		{
		}

		public override void Load()
		{
			if (Window == null)
				return;

			Window.Title = "HolmiumOS ELF Yukleyici";

			_tabs = new TabControl(TabX, TabY, TabWidth, TabHeight)
			{
				SelectedIndexChanged = _ =>
				{
					RefreshOutputTab();
					Init.MarkSceneDirty();
				}
			};

			BuildRunTab(_tabs.AddTab("Calistir", showCloseButton: false));
			BuildResultTab(_tabs.AddTab("Cikti ve Log", showCloseButton: false));

			_tabs.SelectedIndex = 0;
			_tabs.SyncTabVisibility();

			Window.AddControl(_tabs);
			Window.UpdateSize();
			Init.MarkSceneDirty();
		}

		private void BuildRunTab(TabPage page)
		{
			int y = 16;

			page.AddControl(new Label("ELF Dosya Yolu:", PaddingX, y));
			y += LineHeight;

			_pathBox = new TextBox(PaddingX, y, 470, 28)
			{
				Text = "/mnt/media/sda1/hello.elf"
			};
			page.AddControl(_pathBox);
			y += 38;

			page.AddControl(new Label("Argumanlar (boslukla ayrilmis):", PaddingX, y));
			y += LineHeight;

			_argsBox = new TextBox(PaddingX, y, 470, 28)
			{
				Text = ""
			};
			page.AddControl(_argsBox);
			y += 44;

			var runButton = new Button("Calistir", PaddingX, y, 110, 32)
			{
				ClickAction = RunElfFromUi
			};
			page.AddControl(runButton);

			var infoButton = new Button("ELF Bilgisi", PaddingX + 122, y, 120, 32)
			{
				ClickAction = InspectElfFromUi
			};
			page.AddControl(infoButton);

			var clearOutputButton = new Button("Ciktiyi Temizle", PaddingX + 254, y, 130, 32)
			{
				ClickAction = ClearOutputs
			};
			page.AddControl(clearOutputButton);

			y += 48;

			_statusLabel = new Label("Durum: Hazir", PaddingX, y);
			page.AddControl(_statusLabel);
			y += LineHeight;

			page.AddControl(new Label("Not: x86-64 static PIE (-static-pie) ELF dosyalar desteklenir.", PaddingX, y));
		}

		private void BuildResultTab(TabPage page)
		{
			int y = 16;

			_exitCodeLabel = new Label("Cikis Kodu: -", PaddingX, y);
			page.AddControl(_exitCodeLabel);
			y += LineHeight;

			_errorLabel = new Label("Hata: -", PaddingX, y);
			page.AddControl(_errorLabel);
			y += LineHeight + 6;

			page.AddControl(new Label("Program Ciktisi:", PaddingX, y));
			y += LineHeight;

			_outputLabel = new Label("(Cikti yok)", PaddingX, y);
			page.AddControl(_outputLabel);
			y += 90;

			page.AddControl(new Label("Son Loglar:", PaddingX, y));
			y += LineHeight;

			_logsLabel = new Label("(Log yok)", PaddingX, y);
			page.AddControl(_logsLabel);
		}

		private void RunElfFromUi()
		{
			string path = (_pathBox?.Text ?? "").Trim();
			if (string.IsNullOrWhiteSpace(path))
			{
				SetStatus("Durum: Dosya yolu bos olamaz");
				SendNotification("ELF Yukleyici", "Lutfen bir ELF dosya yolu gir.", NotificationType.Warning);
				return;
			}

			string resolvedPath = FileSystemManager.ResolvePath(path);
			_lastPath = resolvedPath;

			string rawArgs = (_argsBox?.Text ?? "").Trim();
			string[] args = string.IsNullOrEmpty(rawArgs)
				? Array.Empty<string>()
				: rawArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries);

			CosmosCallsImpl.Output.Clear();

			ElfResult result = ElfManager.Execute(resolvedPath, args);
			string programOutput = CosmosCallsImpl.Output.ToString();
			CosmosCallsImpl.Cleanup(flush: true);

			_lastExitCode = result.ExitCode;
			_lastError = string.IsNullOrWhiteSpace(result.Error) ? "Yok" : result.Error;
			_lastOutput = string.IsNullOrWhiteSpace(programOutput) ? "(Cikti yok)" : programOutput.TrimEnd();

			if (result.Error == null)
			{
				SetStatus($"Durum: Tamamlandi (Kod: {result.ExitCode})");
				SendNotification("ELF Calisti", $"{resolvedPath} cikis kodu {result.ExitCode} ile bitti.", NotificationType.Info);
			}
			else
			{
				SetStatus($"Durum: Hata ({result.Error})");
				SendNotification("ELF Hatasi", result.Error, NotificationType.Error);
			}

			RefreshOutputTab();
			Init.MarkSceneDirty();
		}

		private void InspectElfFromUi()
		{
			string path = (_pathBox?.Text ?? "").Trim();
			if (string.IsNullOrWhiteSpace(path))
			{
				SetStatus("Durum: Dosya yolu bos olamaz");
				return;
			}

			string resolvedPath = FileSystemManager.ResolvePath(path);
			if (!ElfManager.IsElf(resolvedPath))
			{
				SetStatus("Durum: Gecerli bir ELF64 degil");
				SendNotification("ELF Bilgisi", "Dosya bulunamadi veya ELF64 basligi gecersiz.", NotificationType.Warning);
				return;
			}

			try
			{
				byte[] bytes = FileSystemManager.ReadBytes(resolvedPath);
				var elf = new Elf64(bytes, resolvedPath);
				elf.PrintElfInfo();
				elf.FreeElf();

				SetStatus("Durum: ELF bilgisi LogManager'a yazildi");
				RefreshOutputTab();
				Init.MarkSceneDirty();
			}
			catch (Exception ex)
			{
				LogManager.Error("ELF64", ex.Message);
				SetStatus("Durum: Bilgi okunamadi");
				RefreshOutputTab();
				Init.MarkSceneDirty();
			}
		}

		private void ClearOutputs()
		{
			CosmosCallsImpl.Output.Clear();
			_lastOutput = "(Cikti yok)";
			_lastError = "-";
			_lastExitCode = -1;
			SetStatus("Durum: Cikti temizlendi");
			RefreshOutputTab();
			Init.MarkSceneDirty();
		}

		private void RefreshOutputTab()
		{
			if (_exitCodeLabel != null)
				_exitCodeLabel.Text = $"Cikis Kodu: {(_lastExitCode == -1 ? "-" : _lastExitCode.ToString())}";

			if (_errorLabel != null)
				_errorLabel.Text = $"Hata: {_lastError} ({(string.IsNullOrEmpty(_lastPath) ? "-" : _lastPath)})";

			if (_outputLabel != null)
				_outputLabel.Text = TruncateForUi(_lastOutput, 320);

			if (_logsLabel != null)
			{
				LogEntry[] allLogs = LogManager.GetLogs();
				List<string> recent = new List<string>();
				for (int i = allLogs.Length - 1; i >= 0 && recent.Count < 4; i--)
				{
					var entry = allLogs[i];
					if (entry.Source == "ELF64" || entry.Source == "FaultManager")
						recent.Add($"[{entry.Source}] {entry.Message}");
				}
				recent.Reverse();
				_logsLabel.Text = recent.Count > 0 ? TruncateForUi(string.Join(" | ", recent), 320) : "(ELF/Fault logu yok)";
			}
		}

		private void SetStatus(string text)
		{
			if (_statusLabel != null)
				_statusLabel.Text = text;
		}

		private static string TruncateForUi(string text, int maxLen)
		{
			if (string.IsNullOrEmpty(text))
				return "";
			return text.Length <= maxLen ? text : text.Substring(0, maxLen) + "...";
		}

		public override void Close()
		{
			_tabs = null;
			_pathBox = null;
			_argsBox = null;
			_statusLabel = null;
			_exitCodeLabel = null;
			_errorLabel = null;
			_outputLabel = null;
			_logsLabel = null;
		}
	}
}