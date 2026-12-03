# OnAir Next

为 Windows 11 重新编写的 Bangumi 桌面追番应用。基于对 **onAir 0.1.4（2012）AIR 安装包**的静态行为分析，使用 C#、.NET 10 和微软原生 WPF Fluent 主题实现。

独立项目，与 Bangumi 官方无隶属关系。**不包含原作代码、Flash 文件、图标、背景或番剧媒体。**

![原生深色界面，使用合成测试数据](docs/images/settings-dark.png)

## 使用

1. 在 Windows 11 x64 上解压 `OnAirNext-0.3.0-win-x64-standalone.zip`，运行 `OnAirNext.exe`。独立版包含所需运行时，无需安装 Adobe AIR 或 Flash。
2. 在「每日放送」选择星期，或搜索动画、三次元、书籍、音乐和游戏。双击条目、按 Enter 或点击「详情」。
3. 在详情中保存收藏状态、评分、标签、评论和私密设置；在「章节与进度」标记想看、看过、抛弃或清除标记。「看到这里」只处理相同章节类型。
4. 本地记录即时保存在当前用户的 `%LOCALAPPDATA%\OnAirNext`。联网账户是可选功能。
5. 需要同步时，在设置中打开 [Bangumi 令牌页面](https://next.bgm.tv/demo/access-token)，生成自己的个人访问令牌并连接。令牌由 Windows DPAPI 加密保存在本机，不包含在备份中。
6. 「拉取云端」读取收藏资料，保留尚未上传的本地修改。章节进度在条目内单独拉取。「上传待同步」和「上传此条目」会显示目标账户供核对；未点击上传不会自动写入云端。

收藏支持想看、看过、在看、搁置、抛弃五种状态。章节的本地计数和最近读取的云端计数分别显示，特别篇与 OP/ED 不计入本篇进度。

## Windows 原生体验

- 微软 WPF Fluent 控件与系统强调色，支持系统、浅色、深色主题；主题选择会保存。
- 保留系统标题栏、窗口调整、最大化、吸附和标准文件对话框。
- Segoe UI Variable 字体、系统 Segoe Fluent Icons、8 px 卡片圆角、清晰的导航和页面层级。
- 键盘：Tab 导航、Enter 打开/搜索、Ctrl+F 搜索、F5 刷新、Esc 取消网络请求。播放器空格切换播放/暂停。
- 支持高对比主题和 Per-Monitor V2 DPI。实际辅助技术与跨显示器测试仍需进一步进行。

设计参考：[微软 Windows 设计指南](https://learn.microsoft.com/windows/apps/design/)、[原生 UX 最佳实践](https://learn.microsoft.com/windows/apps/get-started/best-practices)、[WPF Fluent 官方文档](https://github.com/dotnet/wpf/blob/main/Documentation/docs/using-fluent.md)。

## 本地播放

可打开本地媒体，支持播放、暂停、停止、进度与音量控制。使用 Windows 媒体组件，具体格式取决于系统编解码器。可在详情中输入自己的 HTTPS 来源，并在默认浏览器打开。

2012 版依赖的 Flash 播放器和第三方解析接口未移植；此应用不提供视频来源、下载、DRM 绕过或字幕引擎。已验证本地 WAV 打开、暂停及恢复，尚未对各类视频格式作全面兼容测试。

## 构建与测试

需要 **Windows 11 x64、.NET 10 SDK、PowerShell 7**。应用和测试没有额外 NuGet 包依赖；独立版首次发布会下载微软运行时包。

```powershell
pwsh -File scripts/build.ps1 -SelfContained -UiTests
```

产物位于 `artifacts/`。添加 `-LiveTests` 可进行真实 Bangumi 公开接口测试，不需要令牌，也不会修改账户。

```powershell
dotnet build OnAirNext.sln -c Release -m:1 -p:UseSharedCompilation=false
dotnet run --project tests/OnAirNext.Tests -c Release
dotnet run --project tests/OnAirNext.Tests -c Release -- --live
dotnet run --project src/OnAirNext.App -c Release
```

图形与媒体测试需交互式 Windows 桌面。`OnAirNext.exe --smoke-test <目录>` 使用隔离的合成测试记录、无真实账户并写出测试日志与界面捕获。捕获由 WPF 视觉树生成，Mica 以对应的纯色基底合成，不是完整桌面截图。GitHub Actions 运行构建和离线核心测试，不运行需要桌面的媒体测试。

发布检查（Python 3，先将待发布文件加入 Git）：

```powershell
python scripts/audit.py
```

## 数据与恢复

- `library.json`：收藏、评论、章节与待同步修改。原子替换写入；上一个版本保存在 `.bak`。
- `calendar.json`：公开放送缓存；离线可查看上次已加载日历。详情和章节在收藏时缓存。
- `preferences.json`：应用主题。
- `account.bin`：Windows 当前用户加密的访问令牌。不要分享此文件；其他设备不能直接解密。
- 主记录损坏时保留 `.corrupt-*`，并尝试读取 `.bak`；不会静默丢弃原文件。
- 导出备份包含个人收藏、评论和进度，请妥善保管。导入按更新时间合并，并将导入内容标记为本地待同步。上传前核对目标账户。
- 云端拉取不会删除仅存在本地的条目；这是合并，不是完整镜像。部分上传失败时，已完成的章节会记录检查点，未发送的修改保持待同步。

## 已知边界

- 公开日历、搜索、条目和章节接口已作真实请求验证；授权写入以模拟 HTTP 测试验证，**未用真实用户令牌验证**。
- 没有移植旧版通知计数、自动更新器、托盘最小化、内嵌网页/Flash、资源下载按钮。讨论、角色、制作人员与评论日志在默认浏览器打开。
- 目前使用通用系统图标，没有打包番剧封面或原作美术。
- 构建未代码签名，未作为 MSIX/商店安装包发布。发布渠道与签名是后续工作。
- API 由 Bangumi 提供并可能变化。网络失败会显示错误，可继续使用本地记录。

见 [恢复依据与功能映射](docs/REVERSE_ENGINEERING.md)、[测试证据](docs/TEST_EVIDENCE.md)、[安全与发布检查](docs/SECURITY_REVIEW.md)、[更新记录](CHANGELOG.md)。

## 署名与许可

新编写的源代码使用 [MIT License](LICENSE)。原作署名与工具、运行时说明见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。原始 AIR 未附带可确认的开源许可，本项目不对原作重新授权，也不分发它。

English: An independently rewritten Windows 11 Bangumi watch tracker inspired by the behavior of onAir 0.1.4. Native WPF Fluent UI, local-first collection/episode management, optional explicit Bangumi synchronization, backups, and local media playback. No original binary, decompiled source, artwork, or anime media is redistributed.
