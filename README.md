# 海斗参谋 · Windows 桌面版

## 下载与启动

[下载最新版 Windows 软件包](https://github.com/hsy-bw/aram-augment-helper/raw/refs/heads/main/releases/HaidaoMayhem-Windows.zip)

下载后解压整个压缩包，双击“海斗参谋.exe”。请保留压缩包内的 DLL、数据、OCR 语言模型和许可文件；不需要启动浏览器或本地服务器。

## 功能与要求

- 从英雄联盟客户端本地接口同步所选英雄。
- 自动检测受 Windows 权限限制时，可点“定位客户端”选择 `LeagueClientUx.exe`；路径只保存在本机。
- 游戏窗口处于前台时，在本机识别候选海克斯，并在独立窗口显示历史观察胜率、适配差值和样本量。
- 支持 Windows 10/11 64 位；需要 Microsoft Edge WebView2 Runtime。
- 若 OCR 初始化提示缺少运行库，请安装 [Microsoft Visual C++ 2015–2022 x64 Runtime](https://aka.ms/vs/17/release/vc_redist.x64.exe)。

## 构建

Windows 下运行：

```powershell
.\desktop\build.ps1
```

默认会先刷新公开统计快照再打包；无网络时可用 `-SkipDataRefresh` 打包当前快照。输出位于 `desktop\release`。

网页发布已停止；请从上方下载 Windows 软件包。

## 数据与规则说明

统计数据来自 [aramhex-data](https://github.com/czgreat/aramhex-data)，采用 CC BY-NC 4.0，仅限非商业用途并保留来源。观察胜率是历史相关性，不表示海克斯导致了胜利。每个软件包会在使用说明中记录其数据补丁版本与快照时间。

这是非官方工具，与 Riot Games 无隶属关系。Riot 的开发者规则将海克斯胜率展示列为不批准的功能；本工具未获 Riot 批准，使用者需自行了解并承担相关规则风险。
