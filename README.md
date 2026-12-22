# EnvDesk 1.3.1

本地桌面环境变量管理器。环境变量管理完全在本机运行，无需账号或额外安装 .NET，读取配置时不执行终端启动脚本。更新功能默认离线，没有遥测或远程同步。只用本地文件，避免选择网络磁盘、云同步目录或指向它们的链接。

[下载最新版本](https://github.com/TatsuyaPan/EnvDesk/releases/latest) · [浅色界面](docs/light.png) · [MIT 许可证](LICENSE)

![EnvDesk 深色界面，示例数据](docs/dark.png)

## 1.3.1 Windows 终端检测修复

修复 Git Bash、MSYS2、Cygwin、VS Code 和 Cursor 安装在非默认位置时可能漏检的问题。检测时会区分 Git、MSYS2 和 Cygwin 自带的 mintty，确保 MSYS2 和 Cygwin 的启动程序与 Bash 配置文件来自同一个安装目录。

## 1.3.0 检查与下载更新

打开主窗口左下角或托盘菜单的「应用更新」。模式选择立即生效，保存在本机。

| 更新模式 | 何时联网 |
| --- | --- |
| 完全离线（默认） | 不发送更新请求。切回此模式会取消当前检查或下载。 |
| 手动检查 | 仅在点击「检查更新」或确认下载后联网。 |
| 每天自动检查 | 应用运行期间（含托盘常驻）每 24 小时检查一次。启用或重启时，若从未检查或距上次尝试已满 24 小时，会立即检查。仍可手动重试。 |

发现新版时，侧栏和托盘菜单会显示版本号。打开「应用更新」查看更新说明、适用于本机的 ZIP 文件名和大小。点击「下载更新包」选择本机文件夹。下载可取消，关闭更新面板后仍可重新打开查看进度。程序会核对文件大小和 GitHub 提供的 SHA-256，校验通过才保存 ZIP，不覆盖同名文件。**不会自动安装、解压或重启。** 请先保存编辑，退出 EnvDesk，停止使用该程序的 MCP 连接，再手动更换应用。

仅检查 [EnvDesk 最新正式版](https://github.com/TatsuyaPan/EnvDesk/releases/latest)，跳过预发布版和旧版。检查请求访问 `api.github.com`，下载访问 `github.com` 及其附件域名 `release-assets.githubusercontent.com`、`objects.githubusercontent.com`，遵循系统网络代理设置。GitHub 可见常规网络请求信息，如出口 IP。更新模块不发送环境变量、配置、备份或设备标识。独立 MCP 进程不检查更新。

使用 v1.2.1 或更早版本时，请先从发布页手动下载带有此功能的版本。

## 1.2.1 更新

关闭主窗口后默认在后台运行。可从 Windows 系统托盘或 macOS 菜单栏恢复窗口，也可以从菜单或主窗口右下角退出。详见[关闭窗口与退出](#关闭窗口与退出)。

## 1.2 新功能

- 点击左上角月亮或太阳切换外观，重启后保留选择。
- 默认仅显示本机检测到的工具、系统环境与手动添加的配置。勾选「显示全部终端」可以看到本平台支持的全部目标，重启后保留选择。点击左下角「检测」重新扫描常见安装目录与 PATH。未检测到的程序可以预先配置，启动按钮会禁用。点击「终端配置」旁的加号添加自定义 Shell 文件，移除快捷项不会删除文件。
- **快捷启动** 可打开当前终端或编辑器，具体行为见下方支持清单。
- **变量组** 可按名称保存常用组合，按组或多选导入、导出和复制，支持 JSON、INI 和 .env。
- **本机 MCP** 通过标准输入输出连接，按变量名分别授予读取、写入、检查和请求本机输入的权限。仅在显式传入 `--mcp` 时启用。
- **编辑 PATH** 可逐行修改、增删、上下排序、保留首项去重。直接路径显示本地检查结果。含变量、跨环境、网络路径和外接卷会跳过检查。对于动态表达式，请先核对实际值再决定是否覆盖。
- **对比与复制** 并排查看当前配置和目标配置。勾选后点击复制，覆盖目标同名变量，不删除其他项。敏感值保持遮罩。跨系统复制不会自动转换路径。
- **历史记录** 按目标分别保存 1.2 起的变量修改。选择某次修改，确认后恢复到该次写入之前，撤销之后的更改。回滚本身也有历史记录。若变量已被外部改动，会拒绝覆盖。

## 启动

- macOS 14 及以上，Apple 芯片选 osx-arm64，Intel 选 osx-x64。解压后把 EnvDesk.app 拖到「应用程序」。应用采用本地临时签名，未经过 Apple 公证。
- Windows 10/11 选 win-x64 或 win-arm64。解压至本地目录，运行 EnvDesk.exe。程序未做商业代码签名。请确认来源和校验值。
- 打开后从左侧选择 Shell。可直接管理终端应用的独立配置，也可管理其中运行的 Shell。应用不会探测其他运行中进程的环境。
- 要查看某个已有会话实际导出的变量，请在该终端直接启动程序。macOS 示例为 `/Applications/EnvDesk.app/Contents/MacOS/EnvDesk zsh`，Windows 示例为 `.\EnvDesk.exe PowerShell`。也可以传入 bash、fish、pwsh、WindowsPowerShell、cmd 或 GitBash。传入的名称仅决定启动时选中的页面。

## 关闭窗口与退出

点击主窗口的关闭按钮会隐藏窗口，EnvDesk 继续在本机运行。未保存的编辑会保留在内存中，已展开的敏感变量会重新遮罩。

- **Windows** 在任务栏右下角找到 EnvDesk 图标，图标可能收在「显示隐藏的图标」里。单击图标可恢复窗口，右键菜单提供「打开 EnvDesk」和「退出」。
- **macOS** 点击顶部菜单栏的 EnvDesk 图标，选择「打开 EnvDesk」或「退出」。也可以点击程序坞图标恢复窗口。
- **完全退出** 请先保存修改，再点击主窗口右下角或托盘菜单里的「退出」。独立启动的 MCP 进程仍由各自的客户端管理。

## 支持清单与快捷启动

| 系统 | 支持的终端、Shell 和环境 | 「打开」按钮 |
| --- | --- | --- |
| macOS | Zsh、Bash、Fish、PowerShell 7、Nushell | 在 macOS 系统终端启动对应 Shell |
| macOS | iTerm2、launchctl 当前登录会话 | 打开 iTerm2 或系统终端。在 iTerm2 中选择 EnvDesk 动态配置 |
| Windows | CMD 用户环境、系统环境、Windows PowerShell 5.1、PowerShell 7、Git Bash、Nushell、MSYS2、Cygwin | 启动对应程序，系统环境页打开普通 CMD，不自动提权 |
| Windows | Windows Terminal、WSL | 打开选中的配置或发行版 |
| macOS 和 Windows | VS Code、Cursor | 打开编辑器，再从终端菜单新建集成终端 |

快捷启动使用终端程序自身的加载规则。应用不会把变量值或自定义配置文件拼成命令。首次启动 macOS Shell 时，EnvDesk 在本地创建仅本人可执行的 .command 启动文件。终端自身的启动脚本及编辑器插件可能联网，请按需检查其配置。

## 查看与编辑

「继承」是应用启动时收到的环境快照，在常规 Shell 页面间共用，注册表、编辑器、WSL 和 launchctl 等独立目标只显示各自的配置。在 Finder 中打开时，快照可能和终端不同。刷新按钮重读目标配置文件或用户注册表。要更新快照，请从目标会话重新启动 EnvDesk。

「已配置」包含当前文件中识别出的赋值及 EnvDesk 写入的值。同名配置优先显示。应用只静态识别常见的单行 export、set -gx、$env:NAME 和 Nushell 的 $env.NAME 赋值。带引用、拼接或命令的表达式可能显示原文，复杂语法、条件、间接引入的文件以及其他启动文件的执行顺序无法静态还原。请在真实终端中确认动态值。编辑表达式会用字面量覆盖。

点击标题下的文件路径切换可用配置文件。终端未安装时也能准备配置。Shell 是否加载取决于它的启动选项、执行策略及其他启动脚本。

| 目标 | 写入位置 |
| --- | --- |
| macOS Zsh | 默认 ~/.zshrc，另有 .zprofile、.zshenv，识别启动环境中的 ZDOTDIR |
| macOS Bash | 首个存在的 .bash_profile、.bash_login、.profile，默认 .bash_profile，也可选 .bashrc |
| macOS Fish | ~/.config/fish/config.fish，识别 XDG_CONFIG_HOME |
| PowerShell 7 | macOS 的 ~/.config/powershell 或 Windows 文档目录下 PowerShell 文件夹，可选 profile.ps1 或 Microsoft.PowerShell_profile.ps1 |
| Windows PowerShell 5.1 | 文档目录的 WindowsPowerShell 文件夹，可选上述两种配置文件 |
| Windows Git Bash | .bashrc 或 Bash 登录配置。登录会话请选实际加载的文件 |
| Windows CMD | HKEY_CURRENT_USER\Environment，用户级变量会影响其他应用。可单独查看用户 PATH |
| Windows 系统 | 系统注册表中的环境变量，修改影响所有用户，写入需要管理员权限，应用不会自动提权 |
| WSL | 点击「检测 WSL 发行版」，根据当前用户的 Lxss 注册信息和 Linux 用户目录列出 .bashrc、.zshrc、.profile。通过本机 wsl.localhost 文件桥读写，可能启动发行版。无法访问时请先手动启动，再检测 |
| MSYS2、Cygwin | 检测 PATH 和各本地固定磁盘上的 `msys64`、`cygwin64`，使用对应安装目录下的 `home/用户名`。MSYS2 的 MINGW64 环境可在 MSYS2 页编辑 Bash 启动文件 |
| Nushell | config.nu 或 env.nu，PATH 在启动时转换为列表 |
| macOS launchctl | 读取当前 GUI 登录会话，使用 setenv / unsetenv 修改，注销后失效。只影响后续启动的应用 |
| iTerm2 | 首次写入时创建独立的 EnvDesk 动态配置及本地启动脚本。在 iTerm2 中选择 EnvDesk 启动登录式 Zsh，原有配置不变。Zsh 自身的启动文件可能再次修改变量 |
| Windows Terminal | 用户 settings.json 中 profiles.defaults 或已命名的 profiles.list 配置的 environment 字段。点击标题下的路径切换配置 |
| VS Code、Cursor | 本机默认用户 settings.json 中的 terminal.integrated.env.osx 或 terminal.integrated.env.windows。工作区或特定终端配置可能覆盖这些值 |

集成终端只改对应环境变量对象，保留该对象之外的 JSONC 内容。变量对象内部会重新排版，内部注释不会保留。请勿在程序或第三方工具同步的目录保存敏感变量。

写入前对比文件内容，若外部已更改，请刷新后重试。对 Shell 脚本的新增和修改写在文件末尾的 EnvDesk 标记区。删除原配置或继承变量会写入停用指令，在「已停用」中可恢复。删除覆盖项时可选「仅移除覆盖」。不要手改标记区。只支持 UTF-8 文件。PowerShell 5.1 保存时会补充 UTF-8 BOM。macOS 写入的文件只允许当前用户读写。

**生效时间**　保存后新开终端会话，已有进程的环境不会被改写。Windows 用户变量变更后可能需要完全退出终端宿主并重开，必要时注销再登录。子进程不能直接修改父 Shell 的环境。修改 PATH、HOME 等重要变量前请仔细核对。Windows 用户 PATH 与系统 PATH 会合并。

## 变量组与批量迁移

1. 在工具栏打开「变量组」，输入组名，勾选相关变量并保存。例如把 `APP_URL` 和 `LOG_LEVEL` 放进「开发环境」。一个变量可以加入多个组。
2. 在本机切换环境时，打开「对比与复制」，选择目标和变量组，核对差异后点「复制选中项」。同名值会被覆盖，组外变量保持原样。
3. 跨设备使用时，在「导出」中选择组，或直接多选变量，保存为一个 JSON、INI 或 .env 文件。在目标环境打开「导入」，选择文件，核对勾选项再导入。也可以用目标设备上已有的组筛选文件中的同名变量。

分组仅在本机按名称保存，所有环境共享，导出文件只包含选中的变量名和值。回到「变量组」可选择已有组、改名、调整成员或删除分组。当前环境缺少的成员会保留，删除分组不会删除变量。

搜索时保留其他已选项。「全选结果」追加当前搜索结果，「清空全部」取消所有选择。导出或按组复制时，继承和敏感变量需要手动勾选。

## 导入和导出

使用 UTF-8。导入前预览名称及覆盖数量，可跳过已有项，导入是合并操作。仅导入可信来源的文件，PATH 等变量会改变后续程序行为。JSON 顶层为对象，值为字符串。

```json
{
  "NODE_ENV": "development",
  "LOG_LEVEL": "debug"
}
```

INI 以首个等号分隔，忽略分节标题和独占一行的注释。双引号值按 JSON 字符串解码，可保留空格和反斜杠。普通未加引号的路径按原文读取。

```ini
[environment]
NODE_ENV=development
LOG_LEVEL="debug"
```

.env 支持单行 KEY=VALUE、可选的 export 前缀、单引号原文、双引号 JSON 转义和注释。只处理数据，不执行脚本。导出时用双引号保护空格和特殊字符，请用兼容的 dotenv 读取器加载。

变量名限英文字母、数字、下划线，不能以数字开头。值限单行，不会执行命令、展开环境引用或解释 Shell 语法。导入文件上限 4 MiB。导出跳过停用项、无法解析的表达式和不符合规则的变量。默认排除继承项及名称疑似敏感的变量，勾选后可包含。遮罩只按名称判断，可能漏识别。复制会写入系统剪贴板。

## 备份和恢复

覆盖前自动备份现有文本文件或 Windows 用户或系统环境字符串。「使用说明」中显示本地备份路径。历史记录、备份、导出和配置文件均为明文，可能包含密钥，请妥善保存并定期清理。恢复脚本时请关闭应用，核对备份内容和时间，再用相应 .bak 替换原文件。Windows 可导入对应 JSON 合并恢复，备份之后新增的项需单独删除。Windows 会保留已有注册表项的字符串类型，新项为普通字符串。

## AI 接入与 MCP 权限

每个客户端通过 [MCP stdio](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports) 直接启动本地可执行文件，无需打开主窗口或监听端口。请在可信的个人配置里授权，**参数只写变量名，不写密钥**。下面示例允许读取和修改 `LOG_LEVEL`，允许检查 `MY_API_KEY` 并请求你在本机输入密钥。只需只读访问时去掉 `--write` 和 `--prompt` 及其后面的名称。

[Codex 配置](https://developers.openai.com/codex/mcp/)示例，添加到 `~/.codex/config.toml`。

```toml
[mcp_servers.envdesk]
command = "/Applications/EnvDesk.app/Contents/MacOS/EnvDesk"
args = ["--mcp", "--target", "zsh", "--read", "LOG_LEVEL", "--write", "LOG_LEVEL", "--check", "MY_API_KEY", "--prompt", "MY_API_KEY"]
tool_timeout_sec = 130
```

[支持 mcpServers 的客户端](https://modelcontextprotocol.io/docs/develop/connect-local-servers)可合并以下 JSON。Windows 请将路径换成解压后的实际位置。

```json
{
  "mcpServers": {
    "envdesk": {
      "command": "C:\\Tools\\EnvDesk\\EnvDesk.exe",
      "args": ["--mcp", "--target", "user", "--read", "LOG_LEVEL", "--write", "LOG_LEVEL", "--check", "MY_API_KEY", "--prompt", "MY_API_KEY"]
    }
  }
}
```

重启连接后，可让 AI「用 EnvDesk 检查 MY_API_KEY 是否已配置，若未配置就请求我在本机输入」。确认弹窗的名称和目标属于你刚刚发起的操作。输入框初始为空，不显示旧值。取消、关闭、等待超过两分钟或输入期间客户端断开均放弃本次请求。客户端也可能更早超时。

| 授权参数 | 工具 | 行为 |
| --- | --- | --- |
| `--read` | `env_get(name)` | 返回普通字面值，未配置时返回 `configured=false` |
| `--check` | `env_check(name)` | 只返回是否静态配置，空值也算已配置，不验证密钥有效性 |
| `--write` | `env_set(name, value)` | 直接新增或覆盖普通单行值，无本机确认，仅返回保存状态 |
| `--prompt` | `env_request_secret(name)` | 只能传名称，需图形桌面。你在本机确认并保存后，AI 只收到状态 |

- 每个进程只有一个 `--target`。macOS 支持 `zsh`（.zshrc）、`bash`（.bashrc）、`fish`（config.fish）。Windows 支持 `user`（当前用户注册表，可能影响多个应用）、`gitbash`（.bashrc）、`windows-powershell`（profile.ps1）。两端都支持 `pwsh`（PowerShell 7 的 profile.ps1）。目录遵循上方目标表和启动环境。请核对 ZDOTDIR、XDG_CONFIG_HOME 等设置，使用本机非链接路径。
- 每种参数至多一次，用英文逗号分隔多个名称，如 `--read LOG_LEVEL,NODE_ENV`。不支持通配符，未授权的操作默认拒绝。修改或撤销授权后重启连接。工具不能指定文件、枚举全部变量、读取继承环境或执行命令。已识别的动态表达式只能检查存在性。保存后新开会话生效。
- 疑似敏感名称及本连接中列入 `--prompt` 的名称不能加入普通读写列表。PATH、HOME、NODE_OPTIONS 等高风险项禁止写入。错误授权会阻止启动。对常见凭据格式还会额外拦截，但识别有遗漏。只授权确定可发给模型的普通值，在所有客户端中保持敏感项分类一致。
- **安全边界**　EnvDesk 不记录 MCP 请求，不回显写入值。原配置、备份和历史依然可能含明文，新程序也可能继承密钥。其他客户端、终端、文件或屏幕访问权限不受本接口限制。请限制独立权限，避免让 AI 修改自己的启动配置。普通值可能被客户端记录或发送给模型，切勿在聊天或工具参数中提供秘密。

## 从源码构建

在 macOS 使用 .NET 10 SDK。首次还原依赖需要 NuGet 或已有离线缓存，发布好的应用无需这些工具。运行 `dotnet restore tests` 和 `bash scripts/test.sh`，集成测试需要系统 Bash、Zsh，以及 PATH 上的 pwsh、fish 和 nu。用 `bash scripts/publish.sh` 在 dist/v1.3.1 中生成四个自包含压缩包和校验值，用 `bash scripts/smoke.sh` 在 Apple 芯片 Mac 上断网启动测试两个 macOS 包，Intel 包需要 Rosetta。

Windows 使用 .NET 10 SDK 运行 `dotnet run --project tests`。GitHub 托管的临时 Windows 运行器还会验证随机命名的用户和系统环境变量，并在测试后删除它们。本机测试不会触发该步骤。

## 开源许可

EnvDesk 源码采用 [MIT 许可证](LICENSE)。第三方组件遵循各自的许可证。
