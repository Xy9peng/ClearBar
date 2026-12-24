<!-- 2026/12/24 11:52:13  Xy9peng  补充一分钟公告检查、联查版本与应用内更新的发布核对步骤。 -->
<!-- 2026/12/24 10:19:00  Xy9peng  将手机公告与正式版发布拆分。 -->
# 澄栏 · 公告与推送

## 1. 从手机发布、修改或撤下公告

将[编辑公告](https://github.com/Xy9peng/ClearBar/edit/main/NOTICE.txt)收藏到手机浏览器。使用有仓库写权限的账号登录。若 GitHub App 没有编辑入口，在浏览器打开链接。

1. 在 `NOTICE.txt` 输入一条纯文本，建议第一行写日期和标题，换行写正文。最多 800 个 UTF-16 单位，不写密钥、个人邮箱或内部信息。
2. 点 **Commit changes**，确认目标为 `main`。如仓库要求审查，合并后才生效。可从[公开正文](https://raw.githubusercontent.com/Xy9peng/ClearBar/main/NOTICE.txt)核对内容。
3. 改正文会触发下一次提醒。清空只留换行可撤下。相同正文不会重复提醒，需再发时请标明新日期或更新内容。只保留一条最新公告。

桌面版启动约 30 秒后开始查询。`.05` 之后约每 6 小时查询一次。`.06` 起每分钟查询独立公告，内容没变时复用 GitHub 的 ETag，收到新正文会立即联查一次版本。控制台可将版本检查设为每 10 分钟、30 分钟、2 小时、6 小时或 24 小时，默认 6 小时。

版本与公告开关互相独立。关闭版本提醒后，新公告不会触发版本联查。主动点「检查更新」会查询两者。托盘只显示摘要，点击可查看全文。网络状况及 GitHub 缓存可能造成延迟，每分钟查询不保证一分钟内送达。

旧版 `.03`、`.04` 只识别 Latest 发布说明中的旧公告标记。兼顾这些用户时，可在旧渠道另发一次升级提示。早于 `.03` 的用户需手动更新。给旧版的兼容格式如下。

```markdown
<!-- ClearBar:upgrade-05 -->
请打开发布页，查看新版的独立公告功能。
<!-- /ClearBar -->
```

## 2. 推送新版本

客户端根据 **Latest 正式版的标签**判断是否有更新。单独推送代码、编辑 README、上传 Actions 构建产物或只建标签，都不会触发新版本提醒。

### 准备安装包

1. 确认要发布的代码已合入 `main`。例如下一版可用 `1.0.20261224.06`，对应 Windows 数字构建号可用 `1.0.6.0`。同步 [App.cs](../App.cs) 的两个版本、[app.manifest](../app.manifest)、[Tests.cs](../Tests.cs) 的版本断言。核对 [README](../README.md) 的下载链接。客户端按四段数字比较，第三段必须是八位日期。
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
2. 标题填写「澄栏 ClearBar」和版本号。说明写明变化、适用系统、手动安装前先从托盘退出、实际签名状态和 SHA-256。从 .05 起，公告只需编辑独立文件。
3. 上传 `ClearBar-版本号-win-x64-Setup.exe` 及其 `.exe.sha256`。先用 **Save draft** 保存，核对附件、标签和校验值。不要上传本地测试 MSIX、调试日志或整个 Actions 压缩包。
4. 勾选 **Set as latest release**，不要勾选 **Set as a pre-release**。确认后点 **Publish release**。新版本号高于客户端本地产品版本时，客户端会提示更新。请再核对[最新正式版接口](https://api.github.com/repos/Xy9peng/ClearBar/releases/latest) 中该附件的 `digest` 为 `sha256:` 加上刚才计算的散列值。

`.05` 用户仍需手动下载安装包。从 `.06` 升至更高版本时才可在应用内安装。请保持版本、文件名、上传状态和 SHA-256 都正确，安装包大小不超过 32 MiB。若缺少校验信息、下载中断或安装失败，客户端会提示用户打开正式发布页。

**重要**　旧标签下替换安装包不会产生新版本提醒。需要修复已发布版本时，使用更高版本号发布修复包。客户端只读取当前最新正式版，离线期间已经被替换的内容不会排队补发。

## 3. 发布前核对

- [桌面构建和反馈服务](DESKTOP.md)与[实机测试](NATIVE-TESTING.md)。
- 核对提交身份为 GitHub 隐私邮箱。检查源码、演示图逐帧内容与产物，不携带本机用户名、邮箱、目录、令牌或日志。
- 测试公告用本地样本，不向主分支提交测试文字。Release 和主分支公告会触达真实用户。
