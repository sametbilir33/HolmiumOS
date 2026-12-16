using HolmiumOS.GUI.Controls;
namespace HolmiumOS.GUI.Apps
{
    public class DesktopBackground : AppBase
    {
        public DesktopBackground() : base("Masaüstü Arka Planı") { }
        public override void Load()
        {
            if (Window == null) return;
            Window.AddControl(new Label("Masaüstü arka plan rengini seçin", 16, 14));
            var picker = new ColorPicker(16, 48, 140);
            Window.AddControl(picker);
            var preview = new StatusBar("Önizleme hazır", 16, 92, 240);
            Window.AddControl(preview);
            var apply = new Button("Uygula", 166, 48, 90, 32)
            {
                ClickAction = () => { Init.SetDesktopBackground(picker.SelectedColor); preview.Text = "Arka plan güncellendi"; }
            };
            Window.AddControl(apply);
            Window.UpdateSize();
        }
    }
}