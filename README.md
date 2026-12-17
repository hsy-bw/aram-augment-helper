# 海斗参谋（网页原型）

一个静态网页原型：选择英雄、加入最多三个候选海克斯，并比较观察胜率、相对英雄基准的适配差值与样本量。

## 启动

在项目目录运行任意静态文件服务器后打开首页，例如：

```powershell
python -m http.server 8000
```

浏览器访问 `http://localhost:8000`。页面从 `czgreat/aramhex-data` 的公开 `latest.json` 读取最新常规规则统计，因此需要网络连接；不接入游戏客户端。可在 `app.js` 的 `FALLBACK_PATCH` 指定离线或固定版本路径（需要自行把对应 JSON 文件放入本地并调整数据根地址）。

## 发布到可分享的网址

仓库已包含 GitHub Pages 的静态站点发布工作流：把项目推送到 GitHub 仓库的 `main` 分支后，在仓库设置的 **Pages → Build and deployment → Source** 选择 **GitHub Actions**。每次推送后会自动更新网站，网址格式为 `https://<GitHub用户名>.github.io/<仓库名>/`。GitHub 官方说明了通过 Actions 上传静态文件并部署 Pages 的流程：[配置 Pages 发布源](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site)。

## 数据与推荐口径

- 数据源： [aramhex-data](https://github.com/czgreat/aramhex-data)，当前快照路径由仓库 `latest.json` 提供。
- 仓库 README 标注该统计数据采用 **CC BY-NC 4.0**：必须注明来源，且不得用于商业用途。若计划商用，需另行取得授权或更换数据源。
- 数据源评估：aramhex-data 提供国服英雄 × 海克斯胜率和样本量，适合这个原型；公开说明当前 16.24 快照包含 1,566 万有效对局。`arammayhem.com/data` 提供 CC BY 4.0 的国际服海克斯与英雄选取率、组合目录，但其公开下载表没有胜率，不足以直接支持本功能。Riot 公共 Match API 不提供该模式对局胜负与强化详情；收集真实胜率需要使用有授权的数据，或在用户明确选择加入后从本机客户端采集。
- 观察胜率是该英雄在结束时持有该海克斯的对局胜率；它是相关统计，不表示海克斯导致胜率变化。
- 适配差值展示一个轻度平滑值与该英雄整体胜率的差值，平滑公式为 `(海克斯胜场 + 英雄基准胜率 × 300) / (海克斯局数 + 300)`。卡片上的观察胜率仍展示原始值。
- 候选默认按平滑后的适配差值排序，差值相同再按平滑胜率排序。样本少或少于 2,500 局时降低推荐可信度并显示提醒；该 UI 当前仅做候选排序，不应当解读成真实胜率保证。
- 数字会受到版本、样本来源、玩家水平分组与选取行为影响；当前只使用全体常规规则数据。

## 文件

- `index.html` 页面结构
- `style.css` 响应式样式
- `app.js` 数据读取、筛选和推荐排序

