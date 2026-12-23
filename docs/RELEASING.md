<!-- 2026/12/23 18:25:27  Xy9peng  记录澄栏从 GitHub Releases 接收公告和版本提醒的操作步骤及验证方法。 -->
# 澄栏 · GitHub 公告与版本推送指南

| 想做什么 | 在 GitHub 上从哪里开始 | 需要新安装包吗 |
| --- | --- | --- |
| 给现有用户发一条公告 | [最新正式版](https://github.com/Xy9peng/ClearBar/releases/latest) → 铅笔图标 | 不需要 |
| 修正、撤回公告 | 编辑同一版的发布说明 | 不需要 |
| 提醒用户有新版本 | [创建 Release](https://github.com/Xy9peng/ClearBar/releases/new) | 需要 |
| 检查客户端能读到什么 | [查看公开数据](https://api.github.com/repos/Xy9peng/ClearBar/releases/latest) | 不需要 |

**接收范围**　从 `1.0.20261223.03` 起支持。使用 `.01` 和 `.02` 的用户需要先[手动升级](https://github.com/Xy9peng/ClearBar/releases/latest)。自动提醒默认开启，澄栏运行约 30 秒后首次查询，此后约每 6 小时查询。电脑需能访问 GitHub。用户可以关闭自动提醒，也可以随时手动检查。

## 1. 只发公告

1. 登录有仓库写入权限的 GitHub 账号，打开[最新正式版](https://github.com/Xy9peng/ClearBar/releases/latest)，确认页上有 **Latest** 标记。
2. 点右上角的铅笔图标 **Edit release**。保留原标签、版本标题、下载附件、校验值和更新说明。
3. 在说明的 **Write** 编辑区，把下面三行粘贴到正文顶部，前后各留一空行。只复制框内内容。已有旧公告时替换旧片段，整份说明只保留一条。
4. 修改编号和正文，点 **Preview** 校对，再点 **Update release**。页面预览通常只显示正文，两行标记会被隐藏。保存后按第 3 节验证。

```text
<!-- ClearBar:20261223-01 -->
澄栏已支持动画任务栏。打开面板，选择「动画 → 选择文件」，即可播放本地 GIF 或视频。
<!-- /ClearBar -->
```

- **编号**建议用日期加当天序号。下一条可用 `20261223-02`。编号限 1–48 个英文字母、数字、短横线或下划线。保留示例中的大小写、英文标点和空格。
- **正文**用纯文本。托盘最多预览前 200 个 UTF-16 单元，面板可查看完整内容。两行标记之间最多 800 个 UTF-16 单元，含换行和空格。建议控制在 750 字以内，重要信息放在开头。所有界面语言会看到同一段原文。
- **修正错字**时保留编号。已提示过这条公告的客户端不会仅因文字改变而再次弹窗。需要重新提醒时换用新的唯一编号。
- **撤回**时连同两行标记一起删除，再保存。下一次成功查询后客户端不再展示该条内容，已经送达的 Windows 通知无法撤回。

> 发布说明是公开的。不要写入密钥、个人资料或内部链接。客户端读取原始正文，即使示例放在发布说明的代码块里也可能被识别。请把测试内容留在本地。

## 2. 推送新版本

客户端根据 **Latest 正式版的标签**判断是否有更新。单独推送代码、编辑 README、上传 Actions 构建产物或只建标签，都不会触发新版本提醒。

### 准备安装包

1. 确认要发布的代码已合入 `main`。例如下一版可用 `1.0.20261223.04`，对应 Windows 数字构建号可用 `1.0.4.0`。同步 [App.cs](../App.cs) 的两个版本、[app.manifest](../app.manifest)、[Tests.cs](../Tests.cs) 的版本断言和 [README](../README.md) 下载链接。客户端按四段数字比较，第三段必须是八位日期。
2. 打开 [ClearBar Windows x64](https://github.com/Xy9peng/ClearBar/actions/workflows/build.yml)，点 **Run workflow**，选择 `main` 并运行。成功后打开对应运行记录，在 **Artifacts** 下载 `ClearBar-win-x64-unsigned` 并解压。该流程只构建和测试，不签名、不发布。请记录该次构建的提交号。
3. 在 Windows 11 上试装、运行、退出并检查任务栏恢复。对准备上传的**最终安装包**计算校验值。在只有一个安装包的目录中打开 PowerShell，运行以下命令。

```powershell
$files = @(Get-ChildItem -File -Filter 'ClearBar-*-win-x64-Setup.exe')
if ($files.Count -ne 1) { throw '请只保留一个待发布的安装包' }
$file = $files[0]
$hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $($file.Name)" | Set-Content -LiteralPath ($file.FullName + '.sha256') -Encoding ascii
$hash
```

### 在 GitHub 上发布

1. 打开[创建 Release](https://github.com/Xy9peng/ClearBar/releases/new)。在 **Choose a tag** 选择与安装包产品版本一致的标签。若需创建标签，选择 **Create new tag**，在 **Target** 核对目标提交与构建提交相同。分支已有更新时，请先在实际构建的提交上创建标签。
2. 标题填写「澄栏 ClearBar」和版本号。说明写明变化、适用系统、更新前先从托盘退出、实际签名状态和 SHA-256。需要同时发公告时，按第 1 节放入一条公告。需要延续旧公告时复制原片段并保留原编号。
3. 上传 `ClearBar-版本号-win-x64-Setup.exe` 及其 `.exe.sha256`。先用 **Save draft** 保存，核对附件、标签和校验值。不要上传本地测试 MSIX、调试日志或整个 Actions 压缩包。
4. 勾选 **Set as latest release**，不要勾选 **Set as a pre-release**。确认后点 **Publish release**。新版本号高于客户端本地产品版本时，客户端会提示更新。用户点「打开发布页」后自行下载和安装。

**重要**　旧标签下替换安装包不会产生新版本提醒。需要修复已发布版本时，使用更高版本号发布修复包。客户端只读取当前最新正式版，离线期间已经被替换的内容不会排队补发。

## 3. 验证送达与排查

1. 打开[发布页](https://github.com/Xy9peng/ClearBar/releases/latest)，检查落到的版本和附件。下载一次安装包，用 `Get-FileHash` 核对散列值。
2. 打开[客户端实际读取的接口](https://api.github.com/repos/Xy9peng/ClearBar/releases/latest)，核对 `tag_name`、`draft: false` 和 `prerelease: false`。有公告时，在 `body` 中搜索公告编号和结尾标记。草稿和预发布版不参与提醒。
3. 打开澄栏面板点「检查更新」。如果入口已经显示「公告」或「发现新版本」，先查看并关闭已有内容，再点「检查更新」获取最新结果。验证升级提醒时，用版本低于新标签、且至少为 `.03` 的客户端。
4. 检查自动弹窗时，先让一台开启通知的客户端正常启动并等待约 30 秒。手动检查也会记录已提示内容。Windows 勿扰模式可能隐藏弹窗，可在面板查看。
5. 仍未收到时，只读查看 `%LOCALAPPDATA%\ClearBar\notifications.txt` 中上次记录的版本和公告编号，以及同目录 `recovery.log` 中的 `release check` 错误。不要为测试在公开版本中反复更换编号，真实用户也会收到提醒。

代码入口见 [Updates.cs](../Updates.cs) 与 [App.cs](../App.cs)。GitHub 界面操作可参照[管理发布版本](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository)和[手动运行工作流](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow)。
