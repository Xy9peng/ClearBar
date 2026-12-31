# GitHub 与 Microsoft Store 构建配置

两个版本共用源码，分别读取各自的配置并输出到不同目录。客户端中的参数可以被提取，请勿填写令牌、签名私钥、证书密码或服务端凭据。

## 本地构建

只克隆源码就可以执行以下命令。未配置环境变量时，两个开发版都不嵌入反馈或统计服务地址。Windows x64 上的编译工具要求见[桌面构建说明](DESKTOP.md#构建)。

```powershell
.\build.ps1 -CandidateOnly
.\build.ps1 -Msix
```

两条命令分别编译和测试候选程序，不替换当前程序。没有原生工具链的机器可以为第一条命令追加 `-CompositeOnly`。仅运行 `.\build.ps1` 仍会把 GitHub 版程序移到源码根目录。

## 配置文件

1. 将 [GitHub 模板](../build/config/github.example.json) 或 [商店模板](../build/config/store.example.json) 复制到源码根目录下的 `local/`，按下表重命名。在副本中填写所需字段，保留原始模板。
2. 如需使用其他目录，将当前 PowerShell 进程的 `CLEARBAR_CONFIG_DIR` 设为该目录的绝对路径。未指定时，脚本优先查找与源码目录同级的 `ClearBar-config/`，其次查找 `local/`。两处发生冲突时需显式指定目录。
3. 在源码根目录使用 PowerShell 7 运行 `.\build\release-config.ps1`，检查两份配置的状态。检查不会输出参数值或调用网络服务。可以只配置需要构建的渠道。

| 渠道 | 配置文件 | 必填字段 | 输出目录 |
| --- | --- | --- | --- |
| GitHub | `github.release.json` | `channel=github`、`feedbackUrl`、`countUrl` | `artifacts/github/bin/` |
| Microsoft Store | `store.release.json` | `channel=store`、`identity`、`publisher`、`publisherDisplayName`、`feedbackUrl` | `artifacts/store/bin/` |

### 可选的国内反馈服务

两个渠道都可在各自配置的顶层添加 `"feedbackChinaUrl": "https://feedback.example.org/v1/feedback"`。示例地址只说明格式，需替换为[已部署的收件中继](../services/README.md)。不使用本机配置时，桌面版读取 `CLEARBAR_FEEDBACK_CN_URL`，商店版读取 `CLEARBAR_STORE_FEEDBACK_CN_URL`。省略时保持原来的反馈服务。地址不接受端口、查询参数、凭据或片段，收件邮箱和 SMTP 配置只在服务端保存。此项不参与下载、公告或安装统计分流。

### 可选的分发配置

从 `.14` 起，两个渠道的配置都可以增加 `delivery` 对象。省略时桌面版沿用 GitHub，商店版从 GitHub 读取公告，软件更新由 Microsoft Store 提供。本机用 `-UseLocalConfig` 读取所选渠道的配置。下表中只有第二把公钥可选。

| 字段 | 校验要求 |
| --- | --- |
| `origin` | 上海轻量对象存储桶的 HTTPS 源地址。仅填写主机，不附加路径、端口、身份信息、查询参数或末尾斜杠 |
| `modulus` | 专用 RSA-3072 验签公钥的 384 字节模数，按大端序编码成 Base64，公钥指数为 65537 |
| `secondaryModulus` | 可选的第二把验签公钥，格式同上，必须与第一把不同 |
| `feeds` | 按 `r`、`n`、`p` 的顺序组合。分别启用版本及回滚、公告及历史、安装包。至少一项，商店版只能填 `n` |

这些值在客户端中可读。切勿将私钥、云访问凭据、带签名的临时链接或证书密码放在仓库或客户端中。两个版本共用一个公告源时，应保持公钥列表和顺序一致。未配置可信源时控制台显示「仅 GitHub」，并停用来源选择。

桌面版和商店版都能验证任一已配置的签名，但只信任构建时嵌入的公钥。签名设备各自保存一份私钥。发布工具要求当前用户有且仅有一份与配置匹配的签名证书。切换设备时会用整组公钥验证上一份清单，版本、时间和安装包摘要仍须通过检查。

旧的单公钥配置仍可读取。更换签名设备时先分发含新公钥的客户端，确认过渡后再改用新设备签名。移除公钥只会影响重新构建并安装的客户端。已有客户端不会自动撤销信任。遇到密钥泄露应立即停用相关上传权限并通过可信渠道分发更新。

### 本地验证签名清单

构建两个渠道的候选程序后，在 PowerShell 7 中运行 `./tests/SignedDelivery.ps1`。脚本用一次性密钥和虚构内容验证跨端读取、签名、版本索引、公告分页和撤下。`./tests/ReleaseIsolation.ps1` 还会将不同测试配置嵌入两个候选程序，检查来源隔离。测试不访问线上服务。

`build/delivery.ps1` 将每次生成的文件放入独立的 `artifacts/delivery/` 子目录。`-Kind Fixture` 只生成离线样本。`Release` 和 `Notice` 模式以 GitHub 正式版和 `main` 的 `NOTICE.txt` 为依据，要求当前用户证书库中已有对应的签名证书，使用 `-CertificateThumbprint` 指定。脚本不导出私钥，不上传、不修改访问权限。

- `-Kind Release -Installer <安装包路径>` 校验本机安装包与官方最新附件的文件名、大小、SHA-256 和产品版本。在启用 `p` 时还会匿名回读镜像安装包。生成的索引保留缺失附件的历史版本，回滚不会跳过相邻版本。
- `-Kind Notice` 用指定提交和当前分支各自核对公告。`-IncludeHistory` 另取最近 30 次公告文件变更，按每页最多 10 条输出。只需生成当前公告时省略该选项。使用商店配置时加 `-Msix`。
- 签名覆盖原始 UTF-8 JSON 字节，使用 RSA PKCS#1 v1.5 与 SHA-256。每类清单以签署时的 UTC 秒数递增，同一秒不可签署同类的不同正文。默认有效期为 14 天，`-ValidDays` 可设为 1 至 31 天。过期后客户端改查 GitHub。清单验签与 Windows 安装包代码签名相互独立。

### 镜像工具的行为

使用 Windows 和 PowerShell 7.5 或更高版本。两个发行配置的公告源和验签公钥必须一致。工具不会修改 GitHub、创建正式发行、调用商店提交接口或更改存储桶权限。

| 入口 | 用途 |
| --- | --- |
| `build/publisher.ps1` | 在当前用户的个人证书库中管理签名身份，并用 Windows 数据保护 API 保护本机上传凭据。证书不进入受信任根 |
| `build/mirror.ps1 -Action Check` | 默认离线核对两份配置、签名能力和本机凭据。加 `-Online` 时核对已启用的镜像入口、签名、有效期及 GitHub 当前内容，检查历史页并匿名下载校验最新安装包 |
| `-Action Probe -Apply` | 仅在测试目录写入临时文本，检查禁止覆盖、同名覆盖、匿名读取和清理结果 |
| `-Action Release -Installer <路径>` | 校验已公开的稳定版。先核对安装包，再生成回滚索引和最新版清单 |
| `-Action Notice -IncludeHistory` | 按同一提交读取公告正文，历史页先于当前入口写入。撤下需要明确指定 `-Withdraw` 并确认正式正文为空 |

后两项默认仅预览。实际写入需同时提供 `-Apply` 和预览对应的 `-ApprovedDigest`。摘要绑定渠道、源地址、验签公钥、有效天数、文件和正文。更新与公告分别取得独占锁，写入前再次核对来源。同一版本不得替换安装包。公开对象每次上传都显式设置公开读，随后匿名回读并核对摘要。锁与私有对照对象保持私有。异常中断时不会自动强占其他设备的锁。

GitHub 正式发布和公告变更不会自动写入镜像。版本和公告各自同步、各自续签。同步后运行 `./build/mirror.ps1 -Action Check -Online`。该检查只读，入口缺失、已过期、历史页或安装包不可访问、与 GitHub 内容不符时均会失败。无法访问 GitHub 时也无法确认两端一致。到期前三天会显示续签提醒，客户端过期后回退到 GitHub。

桌面版构建完成后可运行 `./tests/MirrorPublishing.ps1`。该测试使用两个临时身份和内存对象存储，覆盖并发、冲突、签名校验、合规路径与清理，不读取本机发行凭据。

## 使用对应渠道的配置打包

```powershell
# GitHub，以下命令假定 Inno Setup 的 ISCC.exe 已在 PATH 中
.\build.ps1 -CandidateOnly -UseLocalConfig
if ($?) { ISCC.exe .\build\installer.iss }

# Microsoft Store，指定 Windows SDK 中的 MakeAppx.exe
.\build\package.ps1 -MakeAppx (Get-Command MakeAppx.exe).Source -UseLocalConfig
```

- 显式指定 `-UseLocalConfig` 时只读取所选渠道的文件。配置缺失、字段重复、多余或值无效时中止。GitHub 版的反馈与统计地址必须是两个不同的 Apps Script Web 应用地址。
- 商店标识三项按合作伙伴中心的产品标识填写。商店版不嵌入安装统计地址和原生任务栏扩展。商店配置不能与命令行标识或测试签名混用。省略配置和标识时生成 `LocalTest` 包。两种渠道的打包命令都不会上传或送审。
- 不加 `-UseLocalConfig` 时不读取任何发行文件。GitHub 本地构建和现有 Actions 可用 `CLEARBAR_FEEDBACK_URL` 和 `CLEARBAR_COUNT_URL`。商店版对应的默认反馈变量为 `CLEARBAR_STORE_FEEDBACK_URL`。手动运行的桌面候选工作流另需仓库变量 `CLEARBAR_DELIVERY_JSON`，值为桌面配置中的 `delivery` 对象序列化后的 JSON。只填上表四个字段，功能标记用 `rnp`。工作流会检查两把公钥及程序内嵌资源，缺失时停止构建。普通源码检查不依赖该变量，商店版忽略它。
- 执行 `pwsh -NoProfile -File .\tests\ReleaseIsolation.ps1` 可用虚构参数验证两条构建流程。测试输出位于忽略的 `obj/` 下，构建中间文件按渠道放在各自的 `obj/`。
- `local/`、实际发行配置和构建产物均已加入忽略列表。请勿将真实参数写入示例文件。
