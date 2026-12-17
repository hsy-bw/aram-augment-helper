using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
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
        private string lastOcrStatus;
        private readonly string clientPathSettingsFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HaidaoMayhem", "LeagueClientUx.path");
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
            Rectangle bounds;
            if (!TryGetForegroundGameBounds(out bounds))
            {
                SetOcrStatus("等待游戏窗口成为前台窗口");
                return;
            }
            screenScanBusy = true;
            try
            {
                SetOcrStatus("正在读取游戏画面");
                string text = await System.Threading.Tasks.Task.Run(() => CaptureAndRecognize(bounds));
                if (String.IsNullOrWhiteSpace(text))
                {
                    SetOcrStatus("没有识别到文字；请确认游戏画面清晰");
                    return;
                }
                if (browser.CoreWebView2 != null)
                {
                    string payload = new JavaScriptSerializer().Serialize(new { type = "screen-ocr", text = text, capturedAt = DateTime.Now.ToString("HH:mm:ss") });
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

        private void SetOcrStatus(string status)
        {
            if (lastOcrStatus == status || browser.CoreWebView2 == null) return;
            lastOcrStatus = status;
            string payload = new JavaScriptSerializer().Serialize(new { type = "screen-status", status = status });
            browser.CoreWebView2.PostWebMessageAsJson(payload);
        }

        private string CaptureAndRecognize(Rectangle bounds)
        {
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
            string message = e.TryGetWebMessageAsString();
            if (message == "ready") SendClientState(true);
            else if (message == "locate-client") LocateClientExecutable();
        }

        private void LocateClientExecutable()
        {
            string initialDirectory = null;
            try
            {
                if (File.Exists(clientPathSettingsFile))
                {
                    string savedPath = File.ReadAllText(clientPathSettingsFile).Trim();
                    if (File.Exists(savedPath)) initialDirectory = Path.GetDirectoryName(savedPath);
                }
            }
            catch { }

            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "选择英雄联盟客户端程序";
                dialog.Filter = "英雄联盟客户端 (LeagueClientUx.exe)|LeagueClientUx.exe|所有程序 (*.exe)|*.exe";
                dialog.CheckFileExists = true;
                dialog.Multiselect = false;
                if (!String.IsNullOrEmpty(initialDirectory)) dialog.InitialDirectory = initialDirectory;
                else if (Directory.Exists(@"C:\Riot Games\League of Legends")) dialog.InitialDirectory = @"C:\Riot Games\League of Legends";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    string settingsDirectory = Path.GetDirectoryName(clientPathSettingsFile);
                    Directory.CreateDirectory(settingsDirectory);
                    File.WriteAllText(clientPathSettingsFile, dialog.FileName, Encoding.UTF8);
                    lockfilePath = FindLockfileFromExecutable(dialog.FileName);
                    SetClientState(lockfilePath == null
                        ? "已记住客户端位置，但未找到 LCU lockfile · 请确认选择的是 LeagueClientUx.exe"
                        : "已定位客户端，正在连接 LCU", null);
                    clientTimer.Stop();
                    PollLeagueClient(null, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    SetClientState("保存客户端位置失败（" + ex.GetType().Name + "）", null);
                }
            }
        }

        private async void PollLeagueClient(object sender, EventArgs e)
        {
            clientTimer.Stop();
            string stage = "定位 LCU lockfile";
            try
            {
                if (String.IsNullOrEmpty(lockfilePath) || !File.Exists(lockfilePath))
                {
                    string detectionStatus;
                    lockfilePath = FindLockfile(out detectionStatus);
                    if (String.IsNullOrEmpty(lockfilePath))
                    {
                        SetClientState(detectionStatus, null);
                        return;
                    }
                }

                stage = "读取 LCU lockfile";
                string lockfile = String.Empty;
                try { lockfile = ReadLockfile(lockfilePath); }
                catch (IOException) { }

                int port;
                string password;
                if (!TryParseLockfile(lockfile, out port, out password))
                {
                    stage = "读取客户端启动参数";
                    if (!TryGetLcuCredentialsFromProcess(out port, out password))
                    {
                        SetClientState("LCU lockfile 格式不兼容，且未读取到启动参数 · 请点“定位客户端”重选 LeagueClientUx.exe", null);
                        lockfilePath = null;
                        return;
                    }
                }
                stage = "读取对局阶段";
                string phase = await GetLcu("https://127.0.0.1:" + port + "/lol-gameflow/v1/gameflow-phase", password);
                if (phase.Trim().Trim('"') == "ChampSelect")
                {
                    stage = "读取英雄选择会话";
                    string session = await GetLcu("https://127.0.0.1:" + port + "/lol-champ-select/v1/session", password);
                    string championId = FindMyChampionId(session);
                    SetClientState(String.IsNullOrEmpty(championId) ? "正在读取英雄选择" : "已同步客户端英雄", championId);
                }
                else if (phase.Trim().Trim('"') == "InProgress")
                {
                    SetClientState(String.IsNullOrEmpty(lastChampionId)
                        ? "对局已开始 · 请手动选择本局英雄"
                        : "对局中 · 使用本局英雄", lastChampionId);
                }
                else
                {
                    SetClientState("客户端已连接 · 等待选择英雄", null);
                }
            }
            catch (UnauthorizedAccessException)
            {
                lockfilePath = null;
                SetClientState("检测到客户端，但无权读取 LCU 信息；请使用同一 Windows 用户启动", null);
            }
            catch (WebException ex)
            {
                lockfilePath = null;
                string detail = ex.Status == WebExceptionStatus.Timeout ? "连接超时" : "连接被拒绝或接口暂不可用";
                SetClientState("检测到客户端，但 LCU 接口" + detail, null);
            }
            catch (IOException)
            {
                lockfilePath = null;
                SetClientState(stage == "读取 LCU lockfile"
                    ? "客户端已检测到，但 lockfile 暂不可读 · 请点“定位客户端”重选 LeagueClientUx.exe"
                    : "LCU 通信中断（" + stage + "）· 正在自动重试", null);
            }
            catch (Exception ex)
            {
                lockfilePath = null;
                SetClientState("检测到客户端，但读取失败（" + ex.GetType().Name + "）", null);
            }
            finally { clientTimer.Start(); }
        }

        private static string ReadLockfile(string path)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream, Encoding.UTF8, true)) return reader.ReadToEnd();
                }
                catch (IOException)
                {
                    if (attempt == 2) throw;
                    System.Threading.Thread.Sleep(120);
                }
            }
            return String.Empty;
        }

        private static bool TryParseLockfile(string contents, out int port, out string password)
        {
            port = 0;
            password = null;
            if (String.IsNullOrWhiteSpace(contents)) return false;
            string[] parts = contents.Trim().TrimStart('\uFEFF').Split(':');
            if (parts.Length < 5 || !Int32.TryParse(parts[2], out port) || port < 1 || String.IsNullOrEmpty(parts[3])) return false;
            password = parts[3];
            return true;
        }

        private static bool TryGetLcuCredentialsFromProcess(out int port, out string password)
        {
            port = 0;
            password = null;
            try
            {
                foreach (Process process in Process.GetProcessesByName("LeagueClientUx"))
                {
                    try
                    {
                        string commandLine = GetProcessCommandLine(process.Id);
                        string portText = GetCommandLineArgument(commandLine, "--app-port");
                        string token = GetCommandLineArgument(commandLine, "--remoting-auth-token");
                        if (Int32.TryParse(portText, out port) && port > 0 && !String.IsNullOrEmpty(token))
                        {
                            password = token;
                            return true;
                        }
                    }
                    catch { }
                    finally { process.Dispose(); }
                }
            }
            catch { }
            return false;
        }

        private struct NativeUnicodeString
        {
            public ushort Length;
            public ushort MaximumLength;
            public IntPtr Buffer;
        }

        private static string GetProcessCommandLine(int processId)
        {
            const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
            const int ProcessCommandLineInformation = 60;
            IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
            if (process == IntPtr.Zero) return null;
            IntPtr buffer = Marshal.AllocHGlobal(65536);
            try
            {
                int returnedLength;
                int status = NtQueryInformationProcess(process, ProcessCommandLineInformation, buffer, 65536, out returnedLength);
                if (status != 0) return null;
                NativeUnicodeString commandLine = (NativeUnicodeString)Marshal.PtrToStructure(buffer, typeof(NativeUnicodeString));
                long bufferStart = buffer.ToInt64();
                long textStart = commandLine.Buffer.ToInt64();
                if (commandLine.Length == 0 || commandLine.Length % 2 != 0 || textStart < bufferStart + Marshal.SizeOf(typeof(NativeUnicodeString)) ||
                    textStart + commandLine.Length > bufferStart + returnedLength) return null;
                return Marshal.PtrToStringUni(commandLine.Buffer, commandLine.Length / 2);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
                CloseHandle(process);
            }
        }

        private static string GetCommandLineArgument(string commandLine, string name)
        {
            if (String.IsNullOrEmpty(commandLine)) return null;
            string pattern = "(?:^|\\s)\\\"?" + Regex.Escape(name) + "(?:=|\\s+)(?:\"([^\"]*)\"|([^\\s\"]+))\\\"?";
            Match match = Regex.Match(commandLine, pattern, RegexOptions.IgnoreCase);
            if (!match.Success) return null;
            return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        }

        private static string FindLockfile(out string status)
        {
            Process[] clients = new Process[0];
            bool foundClient = false;
            bool readExecutablePath = false;
            bool savedClientPathFound = false;
            string settingsFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HaidaoMayhem", "LeagueClientUx.path");
            try
            {
                if (File.Exists(settingsFile))
                {
                    string savedPath = File.ReadAllText(settingsFile).Trim();
                    savedClientPathFound = File.Exists(savedPath);
                    string savedLockfile = FindLockfileFromExecutable(savedPath);
                    if (savedLockfile != null)
                    {
                        status = null;
                        return savedLockfile;
                    }
                }
            }
            catch { }

            try
            {
                clients = Process.GetProcessesByName("LeagueClientUx");
                foundClient = clients.Length > 0;
                foreach (Process process in clients)
                {
                    try
                    {
                        string executablePath = GetProcessImagePath(process.Id);
                        if (String.IsNullOrEmpty(executablePath))
                        {
                            try { executablePath = process.MainModule.FileName; }
                            catch { }
                        }
                        if (String.IsNullOrEmpty(executablePath)) continue;
                        readExecutablePath = true;
                        string candidate = FindLockfileFromExecutable(executablePath);
                        if (candidate != null) { status = null; return candidate; }
                    }
                    catch { }
                }
            }
            catch { }
            finally { foreach (Process process in clients) process.Dispose(); }

            if (!foundClient && savedClientPathFound) status = "已记住客户端位置，但当前没有检测到客户端进程 · 请打开英雄联盟客户端";
            else if (!foundClient) status = "未检测到客户端进程 · 请打开英雄联盟客户端后等待自动重试";
            else if (!readExecutablePath) status = "检测到客户端进程，但无法读取安装路径 · 请用同一 Windows 用户启动软件和游戏";
            else status = "检测到客户端进程，但尚未找到 LCU lockfile · 客户端启动完成后会自动重试";
            return null;
        }

        private static string FindLockfileFromExecutable(string executablePath)
        {
            if (String.IsNullOrEmpty(executablePath)) return null;
            DirectoryInfo directory;
            try { directory = new DirectoryInfo(Path.GetDirectoryName(executablePath)); }
            catch { return null; }
            for (int i = 0; directory != null && i < 8; i++, directory = directory.Parent)
            {
                string candidate = Path.Combine(directory.FullName, "lockfile");
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        private static string GetProcessImagePath(int processId)
        {
            const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
            IntPtr handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
            if (handle == IntPtr.Zero) return null;
            try
            {
                var path = new StringBuilder(32768);
                uint length = (uint)path.Capacity;
                return QueryFullProcessImageName(handle, 0, path, ref length) ? path.ToString() : null;
            }
            finally { CloseHandle(handle); }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder executableName, ref uint size);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        [System.Runtime.InteropServices.DllImport("ntdll.dll")]
        private static extern int NtQueryInformationProcess(IntPtr process, int informationClass, IntPtr information, int informationLength, out int returnLength);

        private static async System.Threading.Tasks.Task<string> GetLcu(string url, string password)
        {
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string pythonPath = Path.Combine(baseDirectory, "python", "python.exe");
            string helperPath = Path.Combine(baseDirectory, "lcu_request.py");
            if (!File.Exists(pythonPath) || !File.Exists(helperPath))
                throw new IOException("LCU 网络组件缺失，请解压完整软件包后重试");

            var startInfo = new ProcessStartInfo(pythonPath, "\"" + helperPath + "\"")
            {
                WorkingDirectory = Path.GetDirectoryName(pythonPath),
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var process = new Process { StartInfo = startInfo })
            {
                if (!process.Start()) throw new IOException("LCU 网络组件无法启动");
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();
                var input = new System.Collections.Generic.Dictionary<string, string>();
                input["url"] = url;
                input["password"] = password;
                await process.StandardInput.WriteAsync(new JavaScriptSerializer().Serialize(input));
                process.StandardInput.Close();
                bool exited = await System.Threading.Tasks.Task.Run(() => process.WaitForExit(5000));
                if (!exited)
                {
                    try { process.Kill(); }
                    catch { }
                    throw new TimeoutException("LCU 接口连接超时");
                }

                string output = await outputTask;
                await errorTask;
                object parsed = new JavaScriptSerializer().DeserializeObject(output);
                var result = parsed as System.Collections.IDictionary;
                if (result == null) throw new IOException("LCU 网络组件返回无效结果");
                int status = Convert.ToInt32(result["status"]);
                if (status != 200) throw new WebException("LCU HTTP " + status.ToString());
                return Convert.ToString(result["body"]);
            }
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

