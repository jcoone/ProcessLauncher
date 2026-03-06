using System;
using System.Windows.Forms;

namespace ProcessLauncher
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            //Claude created this!!!
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }
}
