# 双渠道构建与换机

两个版本共用源码。配置文件只保存会随客户端分发的参数。任何人都能从安装包中提取这些值，私库存放它们是为了控制修改和同步范围。令牌、签名私钥、证书密码、服务端凭据、用户反馈和统计结果都不放进这两个仓库。

## 日常开发

只克隆源码就可以执行以下命令。未配置环境变量时，两个开发版都不嵌入服务地址。Windows x64 上的编译工具要求见[桌面构建说明](DESKTOP.md#构建)。

```powershell
.\build.ps1 -CandidateOnly
.\build.ps1 -Msix
```

两条命令分别编译和测试候选程序，不替换当前程序。没有原生工具链的机器可以为第一条命令追加 `-CompositeOnly`。仅运行 `.\build.ps1` 仍会把 GitHub 版程序移到源码根目录。

## 在另一台电脑使用发行配置

1. 用有读取权限的账号将配置私库克隆到源码仓库旁，文件夹名为 `ClearBar-config`。两个仓库分别同步，配置仓库只放下表中的两份 JSON。接续摘要不传输文件。
2. 在源码根目录用 PowerShell 7 运行 `.\build\release-config.ps1`。它只检查格式和字段，按渠道报告有效或缺失，不会打印值或调用服务。缺少某一份配置时仍能构建另一版。
3. 需要同步配置变更时，在确认私库工作区干净后运行 `git -C ..\ClearBar-config pull --ff-only`。发布前分别核对两份仓库的提交号。

| 渠道 | 配置文件 | 必填字段 | 输出目录 |
| --- | --- | --- | --- |
| GitHub | `github.release.json` | `channel=github`、`feedbackUrl`、`countUrl` | `artifacts/github/bin/` |
| Microsoft Store | `store.release.json` | `channel=store`、`identity`、`publisher`、`publisherDisplayName`、`feedbackUrl` | `artifacts/store/bin/` |

如果使用其他位置，可以在当前 PowerShell 进程设置 `CLEARBAR_CONFIG_DIR` 为配置目录的绝对路径。独立开发者也可将 [GitHub 模板](../build/config/github.example.json) 和 [商店模板](../build/config/store.example.json) 复制到源码根目录的 `local/`，按表格重命名后填写。请保留模板中的空值。若两个目录同时有配置，须用环境变量明确指定目录。

## 使用对应渠道的配置打包

```powershell
# GitHub，以下命令假定 Inno Setup 的 ISCC.exe 已在 PATH 中
.\build.ps1 -CandidateOnly -UseLocalConfig
if ($?) { ISCC.exe .\build\installer.iss }

# Microsoft Store，指定 Windows SDK 中的 MakeAppx.exe
.\build\package.ps1 -MakeAppx (Get-Command MakeAppx.exe).Source -UseLocalConfig
```

- 显式指定 `-UseLocalConfig` 时只读取所选渠道的文件。配置缺失、字段重复、多余或值无效时中止。反馈与统计地址必须是两个不同的 Apps Script Web 应用地址。
- 商店标识三项按合作伙伴中心的产品标识填写。商店版不嵌入安装统计地址和原生任务栏扩展。商店配置不能与命令行标识或测试签名混用。省略配置和标识时生成 `LocalTest` 包。两种渠道的打包命令都不会上传或送审。
- 不加 `-UseLocalConfig` 时不读取任何发行文件。GitHub 本地构建和现有 Actions 可用 `CLEARBAR_FEEDBACK_URL` 和 `CLEARBAR_COUNT_URL`。商店版只读取 `CLEARBAR_STORE_FEEDBACK_URL`。Actions 不克隆配置私库，仓库变量需要单独维护。
- 执行 `pwsh -NoProfile -File .\tests\ReleaseIsolation.ps1` 可用虚构参数验证两条构建流程。测试输出位于忽略的 `obj/` 下，构建中间文件按渠道放在各自的 `obj/`。
- 源码仓库已忽略真实配置和构建产物。提交前用 `git status --short` 核对文件清单。配置私库只暂存预期的 JSON 文件，避免批量添加整个目录。
