using System;
using System.Windows.Forms;

namespace wee.JsonTool;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        var config = AppConfig.Load();

        using var form = new MainForm(config);
        form.Load += (_, _) => form.StartWorkflow();
        Application.Run(form);
    }
}