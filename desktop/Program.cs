using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Tesseract;

namespace HaidaoMayhemDesktop
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            string nativePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "x64");
            Environment.SetEnvironmentVariable("PATH", nativePath + Path.PathSeparator + (Environment.GetEnvironmentVariable("PATH") ?? String.Empty));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly WebView2 browser = new WebView2();
        private readonly System.Windows.Forms.Timer clientTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer screenTimer = new System.Windows.Forms.Timer();
        private bool initialized;
        private bool screenScanBusy;
        private string lockfilePath;
        private string lastChampionId;
        private string lastStatus;
        private string lastSentChampionId;
        private TesseractEngine ocrEngine;

        public MainForm()
        {
            Text = "海斗参谋 · 海克斯选择助手";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(900, 650);
            ClientSize = new Size(1440, 940);
            BackColor = Color.FromArgb(9, 15, 24);
            browser.Dock = DockStyle.Fill;
            Controls.Add(browser);
            Shown += InitializeBrowser;
            clientTimer.Interval = 2500;
            clientTimer.Tick += PollLeagueClient;
            screenTimer.Interval = 1400;
            screenTimer.Tick += ScanGameScreen;
            FormClosed += (s, e) => { clientTimer.Stop(); screenTimer.Stop(); if (ocrEngine != null) ocrEngine.Dispose(); };
        }

        private async void InitializeBrowser(object sender, EventArgs e)
        {
            if (initialized) return;
            initialized = true;

            string siteFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot");
            if (!File.Exists(Path.Combine(siteFolder, "index.html")))
            {
                MessageBox.Show(this, "程序文件不完整。请解压完整压缩包后再启动海斗参谋.exe。", "无法启动", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }

            string profileFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HaidaoMayhem", "WebView2");

            try
            {
                CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, profileFolder);
                await browser.EnsureCoreWebView2Async(environment);
                browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
                browser.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "aram.local", siteFolder, CoreWebView2HostResourceAccessKind.Deny);
                browser.CoreWebView2.NavigationStarting += HandleNavigationStarting;
                browser.CoreWebView2.NewWindowRequested += HandleNewWindowRequested;
                browser.CoreWebView2.WebMessageReceived += HandleWebMessageReceived;
                browser.CoreWebView2.Navigate("https://aram.local/index.html");
                clientTimer.Start();
                screenTimer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "无法启动内置浏览器。请安装 Microsoft Edge WebView2 Runtime 后重试：\nhttps://developer.microsoft.com/microsoft-edge/webview2/\n\n" + ex.Message,
                    "缺少 WebView2 Runtime",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                Close();
            }
        }

        private async void ScanGameScreen(object sender, EventArgs e)
        {
            if (screenScanBusy) return;
            screenScanBusy = true;
            try
            {
                string text = await System.Threading.Tasks.Task.Run(() => CaptureAndRecognize());
                if (String.IsNullOrWhiteSpace(text)) return;
                if (browser.CoreWebView2 != null)
                {
                    string payload = new JavaScriptSerializer().Serialize(new { type = "screen-ocr", text = text });
                    browser.CoreWebView2.PostWebMessageAsJson(payload);
                }
            }
            catch (Exception ex)
            {
                if (browser.CoreWebView2 != null)
                {
                    string payload = new JavaScriptSerializer().Serialize(new { type = "screen-ocr-error", message = ex.Message });
                    browser.CoreWebView2.PostWebMessageAsJson(payload);
                }
            }
            finally { screenScanBusy = false; }
        }

        private string CaptureAndRecognize()
        {
            Rectangle bounds;
            if (!TryGetForegroundGameBounds(out bounds)) return null;
            using (var bitmap = new Bitmap(bounds.Width, bounds.Height))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);
                string tempFile = Path.Combine(Path.GetTempPath(), "haidou-ocr-" + Guid.NewGuid().ToString("N") + ".png");
                try
                {
                    bitmap.Save(tempFile, System.Drawing.Imaging.ImageFormat.Png);
                    if (ocrEngine == null)
                    {
                        string data = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tessdata");
                        ocrEngine = new TesseractEngine(data, "chi_sim", EngineMode.LstmOnly);
                        ocrEngine.DefaultPageSegMode = PageSegMode.Auto;
                    }
                    using (Pix image = Pix.LoadFromFile(tempFile))
                    using (Page page = ocrEngine.Process(image)) return page.GetText() ?? String.Empty;
                }
                finally { try { File.Delete(tempFile); } catch { } }
            }
        }

        private static bool TryGetForegroundGameBounds(out Rectangle bounds)
        {
            bounds = Rectangle.Empty;
            IntPtr foreground = GetForegroundWindow();
            uint foregroundPid;
            GetWindowThreadProcessId(foreground, out foregroundPid);
            string processName = String.Empty;
            try { processName = Process.GetProcessById((int)foregroundPid).ProcessName; } catch { }
            if (!String.Equals(processName, "League of Legends", StringComparison.OrdinalIgnoreCase)) return false;
            NativeRect rect;
            if (!GetWindowRect(foreground, out rect)) return false;
            bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            return bounds.Width > 320 && bounds.Height > 240;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct NativeRect { public int Left; public int Top; public int Right; public int Bottom; }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

        private void HandleWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.TryGetWebMessageAsString() == "ready") SendClientState(true);
        }

        private async void PollLeagueClient(object sender, EventArgs e)
        {
            clientTimer.Stop();
            try
            {
                if (String.IsNullOrEmpty(lockfilePath) || !File.Exists(lockfilePath))
                    lockfilePath = FindLockfile();

                if (String.IsNullOrEmpty(lockfilePath))
                {
                    SetClientState("未检测到英雄联盟客户端", null);
                    return;
                }

                string[] parts = File.ReadAllText(lockfilePath).Trim().Split(':');
                if (parts.Length < 5) throw new InvalidDataException("lockfile 格式无效");
                int port = Int32.Parse(parts[2]);
                string password = parts[3];
                string phase = await GetLcu("https://127.0.0.1:" + port + "/lol-gameflow/v1/gameflow-phase", password);
                if (phase.Trim().Trim('"') == "ChampSelect")
                {
                    string session = await GetLcu("https://127.0.0.1:" + port + "/lol-champ-select/v1/session", password);
                    string championId = FindMyChampionId(session);
                    SetClientState(String.IsNullOrEmpty(championId) ? "正在读取英雄选择" : "已同步客户端英雄", championId);
                }
                else if (phase.Trim().Trim('"') == "InProgress" && !String.IsNullOrEmpty(lastChampionId))
                {
                    SetClientState("对局中 · 使用本局英雄", lastChampionId);
                }
                else
                {
                    SetClientState("客户端已连接 · 等待选择英雄", null);
                }
            }
            catch
            {
                lockfilePath = null;
                SetClientState("客户端接口暂不可用", null);
            }
            finally { clientTimer.Start(); }
        }

        private static string FindLockfile()
        {
            try
            {
                foreach (Process process in Process.GetProcessesByName("LeagueClientUx"))
                {
                    try
                    {
                        DirectoryInfo directory = new DirectoryInfo(Path.GetDirectoryName(process.MainModule.FileName));
                        for (int i = 0; directory != null && i < 6; i++, directory = directory.Parent)
                        {
                            string candidate = Path.Combine(directory.FullName, "lockfile");
                            if (File.Exists(candidate)) return candidate;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        private static async System.Threading.Tasks.Task<string> GetLcu(string url, string password)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "GET";
            request.Timeout = 1800;
            request.ReadWriteTimeout = 1800;
            request.Headers[HttpRequestHeader.Authorization] = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("riot:" + password));
            request.ServerCertificateValidationCallback = (sender, certificate, chain, errors) =>
                ((HttpWebRequest)sender).RequestUri.IsLoopback;
            using (var response = (HttpWebResponse)await request.GetResponseAsync())
            using (var reader = new StreamReader(response.GetResponseStream())) return await reader.ReadToEndAsync();
        }

        private static string FindMyChampionId(string json)
        {
            var serializer = new JavaScriptSerializer();
            var session = serializer.DeserializeObject(json) as System.Collections.Generic.Dictionary<string, object>;
            if (session == null || !session.ContainsKey("localPlayerCellId")) return null;
            int localCellId = Convert.ToInt32(session["localPlayerCellId"]);
            object team;
            if (!session.TryGetValue("myTeam", out team)) return null;
            var members = team as System.Collections.ArrayList;
            if (members == null) return null;
            foreach (object item in members)
            {
                var member = item as System.Collections.Generic.Dictionary<string, object>;
                if (member == null || !member.ContainsKey("cellId") || Convert.ToInt32(member["cellId"]) != localCellId) continue;
                object id;
                if (member.TryGetValue("championId", out id) && Convert.ToInt32(id) > 0) return Convert.ToString(id);
                return null;
            }
            return null;
        }

        private void SetClientState(string status, string championId)
        {
            if (!String.IsNullOrEmpty(championId)) lastChampionId = championId;
            else if (status == "客户端已连接 · 等待选择英雄") lastChampionId = null;
            if (lastStatus == status && lastSentChampionId == championId) return;
            lastStatus = status;
            lastSentChampionId = championId;
            SendClientState(false);
        }

        private void SendClientState(bool force)
        {
            if (browser.CoreWebView2 == null) return;
            string payload = new JavaScriptSerializer().Serialize(new {
                type = "client-state", status = lastStatus ?? "正在检查英雄联盟客户端", championId = lastSentChampionId
            });
            browser.CoreWebView2.PostWebMessageAsJson(payload);
        }

        private void HandleNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            Uri target;
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out target) &&
                !String.Equals(target.Host, "aram.local", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
                OpenExternal(e.Uri);
            }
        }

        private void HandleNewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;
            OpenExternal(e.Uri);
        }

        private static void OpenExternal(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        }
    }
}
