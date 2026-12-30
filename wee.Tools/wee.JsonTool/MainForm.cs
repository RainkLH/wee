using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace wee.JsonTool;

public class MainForm : Form
{
    private readonly AppConfig _config;
    private string? _currentFile;
    private Process? _vsCodeProcess;
    private readonly SynchronizationContext? _uiContext;

    public MainForm(AppConfig config)
    {
        _config = config;
        _uiContext = SynchronizationContext.Current;
        InitializeComponents();
    }

    private void InitializeComponents()
    {
        this.Text = "wee.JsonTool";
        this.FormBorderStyle = FormBorderStyle.None;
        this.ShowInTaskbar = false;
        this.StartPosition = FormStartPosition.Manual;
        this.Location = new System.Drawing.Point(-32000, -32000);
        this.Size = new System.Drawing.Size(1, 1);
        this.Opacity = 0;

        this.FormClosing += OnFormClosing;
    }

    public void StartWorkflow()
    {
        if (!Directory.Exists(_config.WorkDirectory))
        {
            Directory.CreateDirectory(_config.WorkDirectory);
        }

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        _currentFile = Path.Combine(_config.WorkDirectory, $"{timestamp}.json");

        string? clipboardContent = null;
        try
        {
            if (Clipboard.ContainsText())
            {
                clipboardContent = Clipboard.GetText();
            }
        }
        catch { }

        if (clipboardContent != null && JsonDetector.IsJsonText(clipboardContent))
        {
            File.WriteAllText(_currentFile, clipboardContent);
        }
        else
        {
            File.WriteAllText(_currentFile, "");
        }

        if (string.IsNullOrEmpty(_config.VsCodePath) || !File.Exists(_config.VsCodePath))
        {
            MessageBox.Show(
                "未找到 VS Code 程序路径。\n请编辑 config.ini 文件设置 VsCodePath。",
                "wee.JsonTool - 配置错误",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }

        try
        {
            _vsCodeProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = _config.VsCodePath,
                    Arguments = _currentFile + " -n --wait",
                    UseShellExecute = false
                },
                EnableRaisingEvents = true
            };
            _vsCodeProcess.Exited += OnVsCodeExited;
            _vsCodeProcess.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"启动 VS Code 失败：{ex.Message}",
                "wee.JsonTool - 启动错误",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    private void OnVsCodeExited(object? sender, EventArgs e)
    {
        if (_currentFile == null) return;

        if (!File.Exists(_currentFile) || new FileInfo(_currentFile).Length == 0)
        {
            TryDeleteFile();
            _uiContext?.Post(_ => Close(), null);
            return;
        }

        _uiContext?.Post(_ => PromptSaveAs(), null);
    }

    private void PromptSaveAs()
    {
        var result = MessageBox.Show(
            "VS Code 已关闭。\n是否将文件另存到其他位置？",
            "wee.JsonTool - 保存",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);

        if (result == DialogResult.Yes)
        {
            ShowSaveAsDialog();
        }
        else
        {
            TryDeleteFile();
            Close();
        }
    }

    private void ShowSaveAsDialog()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "另存为 JSON 文件",
            Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            DefaultExt = "json",
            FileName = Path.GetFileName(_currentFile!)
        };

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            try
            {
                File.Copy(_currentFile!, dialog.FileName, true);
                TryDeleteFile();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"保存失败：{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        else
        {
            TryDeleteFile();
        }

        Close();
    }

    private void TryDeleteFile()
    {
        if (_currentFile != null && File.Exists(_currentFile))
        {
            try { File.Delete(_currentFile); } catch { }
        }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_vsCodeProcess != null && !_vsCodeProcess.HasExited)
        {
            try { _vsCodeProcess.Kill(); } catch { }
            _vsCodeProcess.Dispose();
        }
    }
}