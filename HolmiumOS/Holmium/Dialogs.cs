using HolmiumOS.GUI;
using HolmiumOS.GUI.Apps;

namespace Holmium
{
    public static class Dialogs
    {
        public static void ShowMessage(string message)
        {
            AppManager.Run(new MessageBox("H#", message ?? ""));
        }
    }
}
