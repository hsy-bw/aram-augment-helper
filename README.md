# 海斗参谋 · Windows 桌面版

## 下载与启动

[下载最新版 Windows 软件包](https://github.com/hsy-bw/aram-augment-helper/raw/refs/heads/main/releases/HaidaoMayhem-Windows.zip)

下载后解压整个压缩包，双击“海斗参谋.exe”。请保留压缩包内的 DLL、数据、OCR 语言模型和许可文件；不需要启动浏览器或本地服务器。

## 功能

- 从英雄联盟客户端本地接口同步所选英雄。
- 在英雄联盟游戏窗口处于前台时，于本机识别候选海克斯名称。
- 在独立软件窗口显示当前英雄下的海克斯观察胜率、适配差值和样本量；双屏查看更方便。
- 截图只在本机临时处理，随后删除；程序不读取游戏内存、不向游戏发送操作。

## 运行要求

- Windows 10/11，64 位。
- Microsoft Edge WebView2 Runtime。
- 若 OCR 初始化报缺少运行库，请安装 [Microsoft Visual C++ 2015–2022 x64 Runtime](https://aka.ms/vs/17/release/vc_redist.x64.exe)。

## 数据口径

统计快照：16.24。数据来自 [aramhex-data](https://github.com/czgreat/aramhex-data)，许可为 CC BY-NC 4.0，仅用于非商业用途并保留来源。观察胜率表示该英雄在结束时持有该海克斯的历史对局胜率，不代表海克斯导致了胜利。

## 项目与构建

仓库保留软件源码、界面资源、数据快照与打包脚本。Windows 下可运行：

```powershell
.\desktop\build.ps1
```

网页发布已停止；软件请从上方 Windows 压缩包获取。

## Riot 规则提示

这是非官方工具，与 Riot Games 无隶属关系。Riot 的开发者规则将海克斯胜率展示列为不批准的功能；本工具未获 Riot 批准，使用者需自行了解并承担相关规则风险。
