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
- 不加 `-UseLocalConfig` 时不读取任何发行文件。GitHub 本地构建和现有 Actions 可用 `CLEARBAR_FEEDBACK_URL` 和 `CLEARBAR_COUNT_URL`。商店版只读取 `CLEARBAR_STORE_FEEDBACK_URL`。GitHub Actions 使用同名仓库变量。
- 执行 `pwsh -NoProfile -File .\tests\ReleaseIsolation.ps1` 可用虚构参数验证两条构建流程。测试输出位于忽略的 `obj/` 下，构建中间文件按渠道放在各自的 `obj/`。
- `local/`、实际发行配置和构建产物均已加入忽略列表。请勿将真实参数写入示例文件。
