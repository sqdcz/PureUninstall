# 纯净卸载 MSIX 打包

商店版使用 Windows SDK 的 MakeAppx 和自包含 WPF 单文件发布。包内含 .NET 8 桌面运行时，不需要额外下载 Windows App Runtime。

## 构建与验证

在 Windows x64 上安装 .NET 8 SDK，准备 Windows SDK 或 App Certification Kit。使用仓库根目录的 PowerShell 脚本。

```powershell
.\publish.ps1 -Edition full -Store
python src/PureUninstall.App/verify_msix.py dist/PureUninstall-0.3.1-x64-store-unsigned.msix
```

如需指定工具路径，可追加 `-MakeAppx "C:\...\makeappx.exe"`。脚本从 `src/PureUninstall.App/store/Package.appxmanifest` 复制清单并加入 Assets 下的 PNG，不移动工程文件。

## 交付前检查

1. 核实清单的 Identity、Publisher 和 PublisherDisplayName 与 Partner Center 记录一致。更新应用版本时同步更新清单四段式版本号。
2. 检查 MakeAppx 的输出和验证脚本的结果。脚本检查入口文件、图标、依赖及 ZIP 完整性，不执行安装或签名。
3. 使用计划分发渠道对应的签名和验证流程。生成的 `*-unsigned.msix` 仅供打包验证和后续签名。提交前在干净的 Windows 环境验证安装、启动、提权和卸载。

### allowElevation 受限能力的审批说明（提交时会要求填写理由）

> 本应用是 Windows 桌面卸载工具，核心功能是在卸载软件后清理系统级残留：Program Files 下的程序目录、HKLM 注册表项、Windows 服务与计划任务。这些操作需要管理员权限。应用采用「按需提权」设计：仅在用户主动点击卸载/清理并经 UAC 确认后才提升权限，不在启动时强制要求管理员，也不进行任何后台提权操作。allowElevation 受限能力用于实现该按需提权流程。
