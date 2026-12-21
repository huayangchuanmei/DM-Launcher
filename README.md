# DM Launcher

## Windows 源码与签名

DM 自有 Windows 启动器源码及其自有构建脚本按 [GPL-3.0-only](LICENSE) 授权。第三方代码保留各自许可证。此授权不涵盖品牌、图像和第三方游戏内容。请参阅 [Code signing policy](CODE_SIGNING.md) 和构建说明。


DM Launcher is an independently developed Windows desktop launcher for Minecraft: Java Edition. The project is under development and testing.

DM Launcher 是个人开发的 Windows Minecraft Java 版启动器，目前处于开发测试阶段。

## Features / 主要功能

- Minecraft version installation and game instance management.
- Local management of mods, resource packs, shaders, data packs, and worlds.
- Java and launch configuration management.
- LAN and remote multiplayer connection workflows.
- Microsoft account authentication integration, currently being tested.

## Microsoft account authentication / 正版账号认证

DM Launcher uses Microsoft OAuth device-code authorization through MSAL.NET. The intended authenticated flow is Microsoft account sign-in, Xbox Live / XSTS authentication, and Minecraft Services authentication.

Minecraft Services API access is requested to:
- Obtain a Minecraft access token for authenticated game launch.
- Check Minecraft: Java Edition entitlement.
- Retrieve the player's Minecraft profile name and UUID.

Users authorize their own Microsoft accounts on Microsoft's sign-in website. DM Launcher does not ask users to enter their Microsoft password into the launcher.

Application display name: **DM Launcher**

Application (client) ID: `0447776a-ff9e-45ae-833f-ac3fce5a0d9b`

Microsoft authorization has been tested, but the subsequent Minecraft authentication has returned HTTP 403 Forbidden. Minecraft Services API approval has not yet been confirmed, and the complete authenticated launch flow has not been verified successfully.

正版登录用于验证游戏资格、获取真实玩家档案并启动游戏。当前微软网页授权已进行测试，但后续 Minecraft 认证曾返回 403；完整正版登录链路尚未验证通过。

## Local and offline features / 本地及离线功能

Local file and instance management can be used without signing in. The launcher also includes an offline player-name identity mode for single-player use and servers configured to accept offline identities.

An offline identity is separate from a Microsoft-authenticated Minecraft identity. It does not establish game ownership or provide an authenticated session for services or servers that require Microsoft/Minecraft authentication.

本地文件和实例管理无需登录。程序也包含用于单人游戏及允许离线身份服务器的离线玩家名模式。该模式不代表拥有游戏，也不能替代要求正版认证的服务器或服务所需的有效会话。

## Source and development documentation / 源码与开发文档

- [Launcher source](src/DMLauncher)
- [Development notes](docs/progress.md)
- [Design documentation](docs/design)

The repository includes development documentation from different stages. Historical notes may describe earlier prototypes; they should not be interpreted as confirmation that every feature is complete.

仓库中的历史开发记录可能描述早期原型，不代表所有功能已完成或已通过最终测试。

## Feedback / 问题反馈

Please use this repository's Issues to report bugs or ask about the project. Do not include passwords, authentication tokens, or account cache files.

## Disclaimer / 声明

DM Launcher is not an official Minecraft product and is not affiliated with or endorsed by Mojang or Microsoft.

DM Launcher 不是 Minecraft 官方产品，与 Mojang、Microsoft 无隶属或官方背书关系。

## Privacy and security / 隐私与安全

- [Privacy notice / 隐私说明](PRIVACY.md)
- [Account and data controls / 账号与数据控制](DATA-CONTROLS.md)
- [Security reporting / 安全问题反馈](SECURITY.md)

These documents describe the reviewed development implementation and its known limitations.

