# Privacy notice / 隐私说明

Updated: 2026-11-29

DM Launcher is an independently developed Windows application under development. This notice describes the reviewed implementation, not a guarantee that every build or third-party component behaves identically.

## Account authentication / 账号认证

Microsoft sign-in takes place on Microsoft's website using MSAL.NET device-code authorization. The launcher processes authentication results and credentials needed for Xbox/Minecraft authentication, and Minecraft profile information such as player name and UUID. It does not provide a field for entering your Microsoft password.

The launcher account store, microsoft-account.bin in the application's data directory, uses Windows CurrentUser data protection. MSAL maintains a separate authentication cache through its library. Encryption of the launcher account file does not mean all settings, logs, or caches are encrypted.

当前微软授权与后续 Minecraft 认证是不同步骤；完整正版登录仍在测试。程序处理会话凭据、玩家名和 UUID。账号文件使用 Windows 当前用户保护，MSAL 另有独立缓存。

## Local files and optional account discovery / 本地文件与可选账号检测

Instance management processes selected game directories, configuration, resources, saves and installation information. Local settings can include offline names, paths and recent room information.

When you choose the other-launcher account detection feature, the implementation reads known account files for the official launcher, HMCL and PCL2. It extracts available names/email addresses and detects token-related fields for local display. This detection does not import those launchers' tokens for authentication. It does read account files, so avoid using it if you do not want that inspection.

点击“检测其他启动器”后，会读取已知位置的账号文件，显示可读出的名字/邮箱及会话存在情况；不会把该功能描述为“完全不接触账号数据”。

## Network services / 网络服务

Features may connect to Microsoft identity, Xbox and Minecraft Services; game/resource download providers such as Mojang, Modrinth and CurseForge; and configured multiplayer peers, discovery or relay nodes. Providers receive network requests and connection metadata such as source IP addresses. Resource queries may include search text, selected game versions and loader types.

Multiplayer connections can expose network addresses and connection metadata to peers or infrastructure operators. Invitations may contain room access information: share them only with intended participants. Current source includes a default external EasyTier peer at tcp://us01.225284.xyz:11010, which can be changed through peer configuration. Do not assume this infrastructure is operated by DM Launcher or that multiplayer is anonymous.

微软及游戏服务、资源平台、对等玩家与中继/发现节点可能接收相关请求和连接信息。第三方服务适用其各自政策；本说明不保证第三方的保存期限或处理方式。

## Logs and reports / 日志与报告

Diagnostic views read local game logs, crash reports and download task information. The reviewed diagnostic export saves a report locally after you choose a destination; it does not itself submit that report to a support service.

Logs may include player names, file paths, server addresses, device/runtime details and errors. Redaction attempts to hide common tokens, invitations and user-directory paths, but cannot guarantee removal of every sensitive value. Review reports before sharing.

## Retention and controls / 保存与控制

Local files remain until overwritten or removed by the relevant feature or user. No fixed automatic deletion period is promised. Logging out or clearing launcher account storage is not currently verified to erase the separate MSAL cache or browser sessions. See [account and data controls](DATA-CONTROLS.md).

This notice does not claim a completed audit of every executable, dependency, network endpoint or repository history, or promise that no telemetry exists anywhere in third-party software.

## Contact / 联系

For general privacy questions, use repository Issues without including personal data:
https://github.com/huayangchuanmei/DM-Launcher/issues

A dedicated private privacy/support channel has not yet been published. Do not post credentials, full account caches or private logs publicly. This limitation should be addressed before broad distribution.

功能或数据处理改变时，应同步更新本说明。本说明不是 Mojang/Microsoft 的官方政策，也不代表 API 申请已获批准。
