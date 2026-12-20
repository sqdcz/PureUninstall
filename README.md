# 纯净卸载 PureUninstall

![纯净卸载](design/promo/cover-1920x1080.png)

纯净卸载是一个 Windows x64 软件卸载工具，使用 C#、.NET 8 和 WPF。保留左侧导航、深浅色主题和七类残留扫描，不再依赖 WinUI 或 Windows App Runtime。

## 下载

| Windows 10 1809+ / 11 | ZIP 大小 | 使用条件 |
|---|---:|---|
| [轻量版](https://github.com/sqdcz/PureUninstall/releases/download/v0.3.1/PureUninstall-0.3.1-portable-lite.zip) | 约 462 KiB | 需要 [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0) |
| [完整版](https://github.com/sqdcz/PureUninstall/releases/download/v0.3.1/PureUninstall-0.3.1-portable-full.zip) | 约 58 MiB | 内置桌面运行时，适合离线电脑 |

两个版本功能一致。解压后运行 `PureUninstall.exe`，常规浏览无需管理员权限。需要清理系统位置时，可用窗口顶部按钮请求提权。

## 清理前须知

- 普通卸载和批量卸载会先要求确认。卸载未成功时，跳过该软件的残留清理。强制删除会跳过卸载程序，请核对目标和扫描结果。
- 备份选项只保护清理前的文件、目录和注册表快照，无法撤销原卸载程序的操作。计划任务、服务、防火墙规则和 WMI 订阅只记入清单。注册表值按所在键导出，还原时会合并该键中的数据。
- 开启备份后，手动清理和批量清理如遇备份失败，会停止该次清理。安装监控的自动撤销默认关闭，开启后会直接删除命中项，不走手动备份流程。
- 安装追踪展示两次快照之间的新增项，其中可能包含其他程序的改动，请逐项核对。

## 功能

| 功能 | 说明 |
|---|---|
| 软件列表 | 枚举 Win32/MSI/注册表卸载项 + UWP 商店应用，显示图标、版本、厂商、大小、安装日期；搜索/过滤/排序 |
| 卸载 | 优先安静卸载（`QuietUninstallString`），无法启动时回退常规卸载，成功后扫描残留 |
| 七类残留扫描 | 文件目录 / 注册表（Uninstall 项、Software 键、App Paths、MUI Cache、Run 键）/ 计划任务 / 服务 / 启动项 / 防火墙规则 / WMI 订阅 |
| 残留清单 | 扫描结果逐项勾选，显示类型、大小、是否需要管理员 |
| 批量卸载 | 多选入队，顺序执行完整流程（卸载→扫描→备份→清理），实时进度与逐项结果 |
| 强制删除 | 跳过卸载程序，直接扫描并清理残留（对付卸不掉的顽固软件） |
| 备份还原 | 删除前自动备份（注册表导出 `.reg` + 文件快照 + manifest.json），可一键还原 |
| 安全闸 | 系统关键路径/关键服务黑名单；每一项删除前复检；崩溃自动写 `crash.log` |
| 按需提权 | 非管理员时顶部横幅提示，一键 UAC 重启（便携版和未来商店版通用） |
| 更新检查 | 检查 GitHub Releases 最新版本（地址可在设置里改） |
| **安装追踪** | 装前拍快照、装后拍快照，对比目录、文件、注册表、服务、任务及启动项的变化，支持重启后继续 |
| **持久化检测** | 扫描 8 类自启动落脚点（含 Winlogon 劫持、IFEO 调试器劫持、AppInit DLL 注入、WMI 订阅），每项给出可解释的风险依据 |
| **安装监控** | 实时盯着自启动位置，软件偷偷写入即刻记下；可一键撤销，可选自动回滚高风险项 |
| **特征库** | 支持导入 JSON 特征文件（path/name/command 三类匹配），命中即提级并注明来源；可导出模板 |
| **操作日志** | 本地 JSONL 日志，导出文本 / CSV / JSON / 诊断报告 |

## 数据位置

- 备份和清单保存在 `%LOCALAPPDATA%\PureUninstall\Backups`。
- 设置、日志和安装快照保存在 `%LOCALAPPDATA%\PureUninstall`。导出报告可能含本机路径和命令行，分享前请检查。

## 从源码构建

在 Windows x64 上使用 .NET 8 SDK。以下命令从仓库根目录执行。

```powershell
dotnet build PureUninstall.sln -c Release
dotnet run --project test/PureUninstall.Smoke -c Release
dotnet run --project test/PureUninstall.Regression -c Release
.\publish.ps1                # 生成两个单文件版 ZIP，输出到 dist
.\publish.ps1 -Edition lite  # 仅生成轻量版
```

回归测试使用临时文件、模拟的无卸载命令条目和只读的软件列表，覆盖备份往返、失败中止、搜索、队列、主题和导航。不会运行已安装软件的卸载程序。MSIX 打包说明见 [STORE.md](STORE.md)。

## 目录结构

```
PureUninstall/
├── src/PureUninstall.Core/          # 核心库（无 UI 依赖）
│   ├── Models/                      # AppEntry / ResidualItem / 备份与批处理模型
│   └── Services/
│       ├── InstalledApps.cs         # 注册表枚举（Win32/MSI）
│       ├── UwpApps.cs               # UWP 枚举与卸载（PowerShell Appx）
│       ├── Uninstaller.cs           # 卸载执行 + 命令行解析
│       ├── ProcessTree.cs           # 进程树等待（Toolhelp32）
│       ├── BatchUninstaller.cs      # 批量流程编排
│       ├── ResidualScanner.cs       # 扫描编排
│       ├── BackupManager.cs         # 备份/还原（reg.exe + 文件快照）
│       ├── ResidualCleaner.cs       # 残留删除（带安全闸）
│       ├── MatchHelper.cs           # 名称匹配（短名仅精确匹配）
│       └── Scanners/                # 文件/注册表/计划任务/服务/启动项/防火墙/WMI
├── src/PureUninstall.App/           # WPF 应用
│   ├── Pages/                       # 列表/卸载向导/批量/备份/设置
│   ├── ViewModels/                  # AppItemViewModel（图标+副标题）
│   ├── Helpers/IconExtractor.cs     # EXE 图标提取与缓存
│   └── Services/                    # 设置持久化/全局状态/更新检查
├── test/PureUninstall.Regression/   # 流程和 WPF 回归测试
├── test/PureUninstall.Smoke/        # 控制台冒烟测试
├── design/icons/                    # 图标（draw_icon.py 可重新生成）
└── dist/                            # 便携版 zip
```

## 许可

MIT
