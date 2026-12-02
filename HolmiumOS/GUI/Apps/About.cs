using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Storage;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
	public class About : AppBase
	{
		private const int TabX = 12;
		private const int TabY = 12;
		private const int TabWidth = 496;
		private const int TabHeight = 430;

		private const int PaddingX = 14;
		private const int LineHeight = 22;

		private TabControl? _tabs;

		public About() : base("Hakkında")
		{
		}

		public override void Load()
		{
			if (Window == null)
				return;

			Window.Title = "HolmiumOS Hakkında";

			_tabs = new TabControl(TabX, TabY, TabWidth, TabHeight);
			_tabs.SelectedIndexChanged = _ => Init.MarkSceneDirty();

			BuildSystemTab(_tabs.AddTab("Sistem", showCloseButton: false));
			BuildFeaturesTab(_tabs.AddTab("Ozellikler", showCloseButton: false));
			BuildGraphicsTab(_tabs.AddTab("Grafik", showCloseButton: false));
			BuildStorageTab(_tabs.AddTab("Depolama", showCloseButton: false));

			_tabs.SelectedIndex = 0;
			_tabs.SyncTabVisibility();

			Window.AddControl(_tabs);
			Window.UpdateSize();
			Init.MarkSceneDirty();
		}

		private void BuildSystemTab(TabPage page)
		{
			int y = 14;

            var cosmosPicture = new PictureBox(PaddingX, y, 468, 120)
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                ShowBorder = false,
                BackColor = Color.Transparent,
                CornerRadius = 6
            };
            cosmosPicture.LoadFromFile("/cdrom/Resources/Cosmos.png");
			page.AddControl(cosmosPicture);

			y += 132;

			AddLine(page, ref y, "Isletim Sistemi", "HolmiumOS");
			AddLine(page, ref y, "Gelistirici", "Samet Bilir");
			AddLine(page, ref y, "Lisans", "GNU GPL v3.0");

			page.AddControl(new Label("GitHub:", PaddingX, y));
            var repoLink = new LinkLabel("github.com/sametbilir33/HolmiumOS", PaddingX + 55, y)
            {
                ClickAction = () => SendNotification(
                    "HolmiumOS GitHub",
                    "Depoyu acmak icin tarayici uygulamasi gerekiyor.",
                    NotificationType.Info
                )
            };
            page.AddControl(repoLink);

			y += LineHeight + 12;

			AddLine(page, ref y, "Altyapi", "Cosmos OS");
			AddLine(page, ref y, "Surum", "gen3 / NativeAOT");
			AddLine(page, ref y, "Altyapi Lisansi", "BSD-3-Clause");

			y += 8;

			AddLine(page, ref y, ".NET Runtime", Environment.Version.ToString());
			AddLine(page, ref y, "Mimari", Environment.Is64BitProcess ? "64-bit" : "32-bit");
		}

		private void BuildFeaturesTab(TabPage page)
		{
			int y = 14;
			AddFeatureSwitch(page, ref y, "BootConsole", "Cosmos.Kernel.Core.BootConsole.Enabled");
			AddFeatureSwitch(page, ref y, "Interrupts", "Cosmos.Kernel.HAL.Interrupts.Enabled");
			AddFeatureSwitch(page, ref y, "UART", "Cosmos.Kernel.HAL.UART.Enabled");
			AddFeatureSwitch(page, ref y, "PCI", "Cosmos.Kernel.HAL.PCI.Enabled");
			AddFeatureSwitch(page, ref y, "Timer", "Cosmos.Kernel.System.Timer.Enabled");
			AddFeatureSwitch(page, ref y, "Keyboard", "Cosmos.Kernel.System.Input.Keyboard.Enabled");
			AddFeatureSwitch(page, ref y, "Network", "Cosmos.Kernel.System.Network.Enabled");
			AddFeatureSwitch(page, ref y, "Scheduler", "Cosmos.Kernel.Core.Scheduler.Enabled");
			AddFeatureSwitch(page, ref y, "Graphics", "Cosmos.Kernel.System.Graphics.Enabled");
			AddFeatureSwitch(page, ref y, "Mouse", "Cosmos.Kernel.System.Input.Mouse.Enabled");
			AddFeatureSwitch(page, ref y, "Storage", "Cosmos.Kernel.System.Storage.Enabled");
			AddFeatureSwitch(page, ref y, "Fat", "Cosmos.Kernel.System.Filesystems.Fat.Enabled");
			AddFeatureSwitch(page, ref y, "Usb", "Cosmos.Kernel.HAL.Usb.Enabled");
			AddFeatureSwitch(page, ref y, "Audio", "Cosmos.Kernel.System.Audio.Enabled");
			AddFeatureSwitch(page, ref y, "FinalizerThread", "Cosmos.Kernel.Core.FinalizerThread.Enabled");
		}

		private void BuildGraphicsTab(TabPage page)
		{
			int y = 14;

			try
			{
				Canvas canvas = Init.canvas;
				if (canvas == null)
				{
					AddLine(page, ref y, "Durum", "Canvas bulunamadi");
					return;
				}

				AddLine(page, ref y, "Cozunurluk", (int)canvas.Mode.Width + " x " + (int)canvas.Mode.Height);
				AddLine(page, ref y, "Renk derinligi", (int)canvas.Mode.ColorDepth + " bit");
				AddLine(page, ref y, "Yenileme hizi", canvas.RefreshRate + " Hz");

				if (!string.IsNullOrWhiteSpace(canvas.Name))
					AddLine(page, ref y, "Canvas", canvas.Name);

				if (canvas.AvailableModes != null)
					AddLine(page, ref y, "Desteklenen mod", canvas.AvailableModes.Count.ToString());
			}
			catch
			{
				AddLine(page, ref y, "Durum", "Grafik bilgisi alinamadi");
			}
		}

		private void BuildStorageTab(TabPage page)
		{
			int y = 14;

			try
			{
				AddLine(page, ref y, "Aygit sayisi", StorageManager.DeviceCount.ToString());
				AddLine(page, ref y, "Bolum sayisi", StorageManager.Partitions.Count.ToString());

				for (int i = 0; i < StorageManager.Devices.Count; i++)
				{
					var device = StorageManager.Devices[i];
					if (device == null)
						continue;

					string name = string.IsNullOrWhiteSpace(device.Name) ? "Device " + i : device.Name;
					ulong totalBytes = (ulong)device.BlockCount * device.BlockSize;

					AddLine(page, ref y, name, FormatBytes(totalBytes));
					AddLine(page, ref y, "Blok bilgisi", device.BlockCount + " x " + device.BlockSize + " B");
				}
			}
			catch
			{
				AddLine(page, ref y, "Durum", "Depolama bilgisi alinamadi");
			}
		}

		private static void AddLine(TabPage page, ref int y, string name, string value)
		{
			page.AddControl(new Label(name + ": " + value, PaddingX, y));
			y += LineHeight;
		}

		private static void AddFeatureSwitch(TabPage page, ref int y, string label, string switchName)
		{
			bool enabled = AppContext.TryGetSwitch(switchName, out bool val) ? val : true;
			AddLine(page, ref y, label, enabled ? "Aktif" : "Kapali");
		}

		private static string FormatBytes(ulong bytes)
		{
			const ulong KB = 1024UL;
			const ulong MB = KB * 1024UL;
			const ulong GB = MB * 1024UL;
			const ulong TB = GB * 1024UL;

			if (bytes >= TB)
				return (bytes / TB) + " TB";

			if (bytes >= GB)
				return (bytes / GB) + " GB";

			if (bytes >= MB)
				return (bytes / MB) + " MB";

			if (bytes >= KB)
				return (bytes / KB) + " KB";

			return bytes + " B";
		}

		public override void Close()
		{
			_tabs = null;
		}
	}
}