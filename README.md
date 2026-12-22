# EnvDesk 1.0.0

本地桌面环境变量管理器。应用不需要账号、网络、后台服务或额外安装 .NET，不执行终端配置脚本。没有自动更新、遥测或远程同步功能。只用本地文件，避免选择网络磁盘、云同步目录或指向它们的链接。

## 启动

- macOS 14 及以上，Apple 芯片选 osx-arm64，Intel 选 osx-x64。解压后把 EnvDesk.app 拖到「应用程序」。应用采用本地临时签名，未经过 Apple 公证。
- Windows 10/11 选 win-x64 或 win-arm64。解压至本地目录，运行 EnvDesk.exe。程序未做商业代码签名。请确认来源和校验值。
- 打开后从左侧选择 Shell。Terminal、iTerm2、Windows Terminal 和 VS Code 集成终端都按其中运行的 Shell 管理。应用不会探测其他运行中进程的环境。
- 要查看某个已有会话实际导出的变量，请在该终端直接启动程序。macOS 示例为 `/Applications/EnvDesk.app/Contents/MacOS/EnvDesk zsh`，Windows 示例为 `.\EnvDesk.exe PowerShell`。也可以传入 bash、fish、pwsh、WindowsPowerShell、cmd 或 GitBash。传入的名称仅决定启动时选中的页面。

## 查看与编辑

「继承」是应用启动时收到的环境快照，各页共用。在 Finder 中打开时，快照可能和终端不同。刷新按钮重读目标配置文件或用户注册表。要更新快照，请从目标会话重新启动 EnvDesk。

「已配置」包含当前文件中识别出的赋值及 EnvDesk 写入的值。同名配置优先显示。应用只静态识别常见的单行 export、set -gx 和 $env:NAME 赋值。带引用、拼接或命令的表达式可能显示原文，复杂语法、条件、间接引入的文件以及其他启动文件的执行顺序无法静态还原。请在真实终端中确认动态值。编辑表达式会用字面量覆盖。

点击标题下的文件路径切换可用配置文件。终端未安装时也能准备配置。Shell 是否加载取决于它的启动选项、执行策略及其他启动脚本。

| 目标 | 写入位置 |
| --- | --- |
| macOS Zsh | 默认 ~/.zshrc，另有 .zprofile、.zshenv，识别启动环境中的 ZDOTDIR |
| macOS Bash | 首个存在的 .bash_profile、.bash_login、.profile，默认 .bash_profile，也可选 .bashrc |
| macOS Fish | ~/.config/fish/config.fish，识别 XDG_CONFIG_HOME |
| PowerShell 7 | macOS 的 ~/.config/powershell 或 Windows 文档目录下 PowerShell 文件夹，可选 profile.ps1 或 Microsoft.PowerShell_profile.ps1 |
| Windows PowerShell 5.1 | 文档目录的 WindowsPowerShell 文件夹，可选上述两种配置文件 |
| Windows Git Bash | .bashrc 或 Bash 登录配置。登录会话请选实际加载的文件 |
| Windows CMD | HKEY_CURRENT_USER\Environment，用户级变量会影响其他应用。系统级变量不直接删除，可通过用户值覆盖 |

写入前对比文件内容，若外部已更改，请刷新后重试。新增和修改写在文件末尾的 EnvDesk 标记区。删除原配置或继承变量会写入停用指令，在「已停用」中可恢复。删除覆盖项时可选「仅移除覆盖」。不要手改标记区。只支持 UTF-8 文件。PowerShell 5.1 保存时会补充 UTF-8 BOM。macOS 写入的文件只允许当前用户读写。

**生效时间**　保存后新开终端会话，已有进程的环境不会被改写。Windows 用户变量变更后可能需要完全退出终端宿主并重开，必要时注销再登录。子进程不能直接修改父 Shell 的环境。修改 PATH、HOME 等重要变量前请仔细核对。Windows 用户 PATH 与系统 PATH 会合并。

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

变量名限英文字母、数字、下划线，不能以数字开头。值限单行，不会执行命令、展开环境引用或解释 Shell 语法。导入文件上限 4 MiB。导出跳过停用项、无法解析的表达式和不符合规则的变量。默认排除继承项及名称疑似敏感的变量，勾选后可包含。遮罩只按名称判断，可能漏识别。复制会写入系统剪贴板。

## 备份和恢复

覆盖前自动备份现有文本文件或 Windows 用户环境字符串。「使用说明」中显示本地备份路径。备份、导出和配置文件均为明文，可能包含密钥，请妥善保存并定期清理。恢复脚本时请关闭应用，核对备份内容和时间，再用相应 .bak 替换原文件。Windows 可导入对应 JSON 合并恢复，备份之后新增的项需单独删除。Windows 会保留已有注册表项的字符串类型，新项为普通字符串。

## 从源码构建

在 macOS 使用 .NET 10 SDK。首次还原依赖需要 NuGet 或已有离线缓存，发布好的应用无需这些工具。运行 `dotnet restore tests` 和 `bash scripts/test.sh`，集成测试需要系统 Bash、Zsh，以及 PATH 上的 pwsh 和 fish-test（指向 Fish 的可执行链接）。用 `bash scripts/publish.sh` 生成四个自包含压缩包和校验值，用 `bash scripts/smoke.sh` 在 Apple 芯片 Mac 上断网启动测试两个 macOS 包，Intel 包需要 Rosetta。

## 开源许可

EnvDesk 源码采用 [MIT 许可证](LICENSE)。第三方组件遵循各自的许可证。
