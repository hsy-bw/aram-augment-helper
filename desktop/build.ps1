param([switch]$SkipDataRefresh)

$ErrorActionPreference = 'Stop'
$desktopRoot = $PSScriptRoot
$projectRoot = Split-Path -Parent $desktopRoot
$cacheRoot = Join-Path $desktopRoot 'build-cache'
$packageFile = Join-Path $cacheRoot 'microsoft.web.webview2.1.0.4402.50.nupkg'
$packageRoot = Join-Path $cacheRoot 'webview2'
$ocrPackageFile = Join-Path $cacheRoot 'tesseract.5.2.0.nupkg'
$ocrPackageRoot = Join-Path $cacheRoot 'tesseract'
$ocrModelFile = Join-Path $cacheRoot 'chi_sim.traineddata'
$releaseRoot = Join-Path $desktopRoot 'release'
$stageRoot = Join-Path $releaseRoot ('stage-' + [Guid]::NewGuid().ToString('N'))
$appRoot = Join-Path $stageRoot 'HaidaoMayhem'
$siteRoot = Join-Path $appRoot 'wwwroot'
$zipPath = Join-Path $releaseRoot 'HaidaoMayhem-Windows.zip'

if (-not $SkipDataRefresh) {
    python (Join-Path $projectRoot 'scripts\fetch_data.py')
    if ($LASTEXITCODE -ne 0) { throw '刷新统计数据失败；如需使用当前本地快照，可加 -SkipDataRefresh。' }
}

if (-not (Test-Path (Join-Path $packageRoot 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'))) {
    if (-not (Test-Path $packageFile)) { python (Join-Path $desktopRoot 'download_webview2.py') | Out-Null }
    New-Item -ItemType Directory -Force -Path $packageRoot | Out-Null
    Expand-Archive -LiteralPath $packageFile -DestinationPath $packageRoot -Force
}

if (-not (Test-Path (Join-Path $ocrPackageRoot 'lib\net47\Tesseract.dll'))) {
    if (-not (Test-Path $ocrPackageFile)) { python (Join-Path $desktopRoot 'download_ocr.py') | Out-Null }
    New-Item -ItemType Directory -Force -Path $ocrPackageRoot | Out-Null
    Expand-Archive -LiteralPath $ocrPackageFile -DestinationPath $ocrPackageRoot -Force
}
if (-not (Test-Path $ocrModelFile)) { python (Join-Path $desktopRoot 'download_ocr.py') | Out-Null }

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $compiler)) {
    throw '找不到 Windows 自带的 64 位 C# 编译器。'
}

if (-not (Test-Path $releaseRoot)) { New-Item -ItemType Directory -Path $releaseRoot | Out-Null }
New-Item -ItemType Directory -Force -Path $siteRoot | Out-Null

Copy-Item -LiteralPath (Join-Path $projectRoot 'index.html'), (Join-Path $projectRoot 'app.js'), (Join-Path $projectRoot 'style.css') -Destination $siteRoot -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'data') -Destination (Join-Path $siteRoot 'data') -Recurse -Force

$libRoot = Join-Path $packageRoot 'lib\net462'
Copy-Item -LiteralPath (Join-Path $libRoot 'Microsoft.Web.WebView2.Core.dll'), (Join-Path $libRoot 'Microsoft.Web.WebView2.WinForms.dll') -Destination $appRoot -Force
Copy-Item -LiteralPath (Join-Path $packageRoot 'runtimes\win-x64\native\WebView2Loader.dll') -Destination $appRoot -Force
Copy-Item -LiteralPath (Join-Path $packageRoot 'LICENSE.txt') -Destination (Join-Path $appRoot 'LICENSE-WebView2.txt') -Force
Copy-Item -LiteralPath (Join-Path $ocrPackageRoot 'lib\net47\Tesseract.dll') -Destination $appRoot -Force
Copy-Item -LiteralPath (Join-Path $ocrPackageRoot 'x64') -Destination $appRoot -Recurse -Force
Copy-Item -LiteralPath (Join-Path $desktopRoot 'third-party-licenses') -Destination (Join-Path $appRoot '第三方许可') -Recurse -Force
New-Item -ItemType Directory -Force -Path (Join-Path $appRoot 'tessdata') | Out-Null
Copy-Item -LiteralPath $ocrModelFile -Destination (Join-Path $appRoot 'tessdata\chi_sim.traineddata') -Force

$pythonCommand = Get-Command python -ErrorAction Stop
$pythonRoot = Split-Path -Parent $pythonCommand.Source
$bundledPython = Join-Path $appRoot 'python'
New-Item -ItemType Directory -Force -Path $bundledPython | Out-Null
Copy-Item -LiteralPath (Join-Path $pythonRoot 'python.exe'), (Join-Path $pythonRoot 'python311.dll'), (Join-Path $pythonRoot 'python3.dll'), (Join-Path $pythonRoot 'vcruntime140.dll'), (Join-Path $pythonRoot 'vcruntime140_1.dll') -Destination $bundledPython -ErrorAction SilentlyContinue
Copy-Item -LiteralPath (Join-Path $pythonRoot 'Lib'), (Join-Path $pythonRoot 'DLLs') -Destination $bundledPython -Recurse -Force
$pythonLib = Join-Path $bundledPython 'Lib'
foreach ($unusedModule in @('site-packages','test','__pycache__','ensurepip','idlelib','tkinter','turtledemo','curses','distutils','lib2to3','venv')) {
    $unusedPath = Join-Path $pythonLib $unusedModule
    if (Test-Path $unusedPath) { Remove-Item -LiteralPath $unusedPath -Recurse -Force }
}
Get-ChildItem -LiteralPath $pythonLib -Directory -Filter '__pycache__' -Recurse | Remove-Item -Recurse -Force
Get-ChildItem -LiteralPath $pythonLib -File -Filter '*.pyc' -Recurse | Remove-Item -Force
Copy-Item -LiteralPath (Join-Path $pythonRoot 'LICENSE.txt') -Destination (Join-Path $appRoot '第三方许可\Python-License.txt') -Force
Set-Content -LiteralPath (Join-Path $bundledPython 'python311._pth') -Value @('.','Lib','DLLs','import site') -Encoding ASCII
Copy-Item -LiteralPath (Join-Path $desktopRoot 'lcu_request.py') -Destination $appRoot -Force

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$exePath = Join-Path $appRoot '海斗参谋.exe'
$compilerArgs = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+',
    "/out:$exePath",
    "/reference:$(Join-Path $framework 'System.dll')",
    "/reference:$(Join-Path $framework 'System.Core.dll')",
    "/reference:$(Join-Path $framework 'System.Drawing.dll')",
    "/reference:$(Join-Path $framework 'System.Windows.Forms.dll')",
    "/reference:$(Join-Path $framework 'System.Web.Extensions.dll')",
    "/reference:$(Join-Path $ocrPackageRoot 'lib\net47\Tesseract.dll')",
    "/reference:$(Join-Path $libRoot 'Microsoft.Web.WebView2.Core.dll')",
    "/reference:$(Join-Path $libRoot 'Microsoft.Web.WebView2.WinForms.dll')",
    (Join-Path $desktopRoot 'Program.cs')
)
& $compiler $compilerArgs
if ($LASTEXITCODE -ne 0) { throw "C# 编译失败，代码：$LASTEXITCODE" }

$readme = @'
海斗参谋 · 海克斯选择助手（Windows 便携版）

启动：双击 海斗参谋.exe。请保留 wwwroot 文件夹和同目录 DLL，不要只复制 exe。
本程序不需要域名或网络连接即可读取随包数据。首次打开时，浏览器内核会在本机建立用户配置文件。
桌面版会尝试从英雄联盟客户端本机接口同步英雄选择；客户端未运行或接口不可用时可在软件中手动选择。
如果自动检测显示无权读取客户端路径，请点击顶部“定位客户端”，选择 LeagueClientUx.exe。路径只保存在本机，不会上传。
对局时请让英雄联盟游戏窗口处于前台；程序在本机识别画面中的海克斯卡片，并显示观察胜率、适配差值和样本量。双屏时可把本软件放在另一块屏幕查看。
截图识别只在本机进行，临时截图处理后立即删除，不会上传。若画面识别失败，可先确认游戏窗口位于前台并使用简体中文界面。
本机英雄同步使用 Riot 未正式支持的 LCU 接口，客户端更新后可能失效；程序不读游戏内存、不向游戏写入操作，也不上传客户端凭据。
Riot 开发者规则将海克斯胜率展示列为不批准的功能；本软件未获 Riot 批准，使用前请了解并自行承担规则风险。

如提示缺少 WebView2 Runtime，请从微软官方下载并安装 Evergreen Runtime 后重试：
https://developer.microsoft.com/microsoft-edge/webview2/
如 OCR 提示找不到本机运行库，可安装 Microsoft Visual C++ 2015-2022 x64 Redistributable：
https://aka.ms/vs/17/release/vc_redist.x64.exe
软件内置数据快照：__DATA_SNAPSHOT__。重新打包时默认刷新数据；无网络时可使用当前快照。

数据来源：czgreat/aramhex-data，采用 CC BY-NC 4.0。仅限非商业用途，并保留来源说明。
OCR 组件：Tesseract 5.2.0 与 chi_sim 语言模型，许可文件见“第三方许可”文件夹。
'@
$latestData = Get-Content -LiteralPath (Join-Path $projectRoot 'data\latest.json') -Raw | ConvertFrom-Json
$snapshotLabel = "$($latestData.patch) / $($latestData.snapshot_at)"
$readme = $readme.Replace('__DATA_SNAPSHOT__', $snapshotLabel)
Set-Content -LiteralPath (Join-Path $appRoot '使用说明.txt') -Value $readme -Encoding UTF8

if (Test-Path $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
Compress-Archive -Path (Join-Path $appRoot '*') -DestinationPath $zipPath -CompressionLevel Optimal
Remove-Item -LiteralPath $stageRoot -Recurse -Force
Get-Item -LiteralPath $zipPath | Select-Object FullName, Length

