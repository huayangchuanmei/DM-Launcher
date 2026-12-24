# iOS 移植测试记录

## Windows 已执行

- `python ios/test.py` 通过。使用模拟的 VM 名称检查 Java 分支，实际执行动态类加载及外部 JAR 服务测试。此项未运行 iOS Java Zero。
- 使用 tree-sitter-swift 解析 DMApp 下全部 Swift 文件，未发现语法错误。此项未检查类型、链接或 SDK 兼容性。
- Python 编译检查及宿主准备、构建、界面构建脚本的 Bash 语法检查通过。
- 宿主准备脚本成功应用到固定提交的干净工作树，验证了源码替换位置。
- `python ios/tests/check-host-patches.py upstream/Amethyst-reference` 通过固定提交补丁、解释执行参数、图标和 plist 的夹具检查。新增版本目录离线处理和启动环境恢复尚需 Xcode 验证。
- `python ios/tests/test_room_wire.py` 通过，使用安卓实际 RoomWire 与本地字节测试验证清单帧、UUID 字节序和摘要。此项未运行 Swift 网络代码。
- 同一检查现包含安卓 RoomWire 的皮肤会话标记和长度前缀 JSON 回环测试，使用测试处理器。iOS 皮肤交换及 CustomSkinLoader 的运行效果尚未验证。
- `python ios/tests/test_room_directory.py` 通过，使用隔离编译的现有 RoomRelay 在本机回环验证申请、密码、查询、续期和删除。Swift 解码测试需在 Mac 运行 `bash ios/tests/check-room-directory.sh`。
- 新增存档 ZIP 导入导出往返、路径穿越、符号链接、CRC 错误、重名、实例冲突、数据包恢复及联机重试测试夹具，需在 Mac 执行 `bash ios/tests/check-world-archive.sh`。当前 Windows 环境未运行 Swift 测试。
- Modrinth 整合包测试需在 Mac 执行 `bash ios/tests/check-modpack.sh`。原生应用的架构检查需在构建后执行 `bash ios/RuntimeHost/audit-app.sh APP_DIRECTORY`，签名后可附加 `--signed`。

## 尚未验证

- Xcode 编译和链接、iPhone 17 / iOS 26.3 模拟器安装与交互。
- 真机签名与侧载、免 JIT 运行、实际游戏画面、输入、音频与存档。
- Fabric、Quilt、Forge、模组兼容、EasyTier 跨端互联与房间同步。
- 安卓视觉和功能逐项验收，以及第三方依赖分发许可。

当前没有 IPA。构建入口见 [DEVELOPMENT-STATUS.md](DEVELOPMENT-STATUS.md)，功能差距见 [PORTING-CHECKLIST.md](PORTING-CHECKLIST.md)。

## 房主环境通道补充

Windows 端会通过会话 UUID 首字节异或 0x20 请求环境信息。iOS 房主已增加对应响应，并从本地配置读取 Java 主版本。这部分尚未在 Apple SDK 或 Windows/iOS 联机测试。

## 启动与安装器补充

对固定版 Amethyst 宿主的游戏和 Forge 安装器调用移除了 JIT 回调。补丁测试新增相应断言，已在 Windows 通过。Objective-C 编译和实际运行需 Xcode 验证。

## 联机加载器配置补充

对照 Android RoomSession 后，iOS 加入流程会验证本地加载器版本文件的 ID 及基础版本关系后才创建房间实例。Swift 语法解析通过，尚未经 Apple 编译或跨端运行测试。

更新 Amethyst 宿主能力清单，确认其源码包含游戏画面、音频及基础触控、键盘和手柄桥接。DM 侧接入效果、安卓按键布局映射和设备表现均未验证。

Forge/NeoForge 安装器界面现按游戏版本筛选 Maven 版本，NeoForge 版本使用官方 Maven 坐标，并对下载文件执行 SHA-1 校验。此改动尚未经过 Swift 编译或模拟器运行。

根据固定 Amethyst Makefile 中的 iOS ARM64 Java 运行时入口，构建流程现加入 Java 17 和 21。下载到 Windows 临时目录后，`python ios/tests/check-ios-jre.py <archive> 17` 与 `python ios/tests/check-ios-jre.py <archive> 21` 均通过，覆盖固定 SHA-256、release 版本、归档路径、ARM64/iOS JVM 和 JLI Mach-O 检查。完整宿主应用尚未在 Apple SDK 编译，JVM 动态依赖装载和游戏启动未验证。

当前状态重新下载并验证 Java 8 Zero 包，`python ios/tests/check-zero-runtime.py <archive>` 通过。Java 17 和 Java 21 也分别在临时目录完成 Python 解包。三个运行时的归档结构检查不等于 iPhone 真机或 iOS 应用内 JVM 启动验收。

补充了固定 Amethyst 修订的 GPLv3 文本，以及 OpenJDK 8 Zero 的 GPLv2 和 Assembly Exception 文本。构建会把这些声明复制进 app，app 审计脚本会检查文件存在。完整依赖许可清单仍未通过审查，LWJGLX 仍是分发阻塞项。

EasyTier FFI 的 Cargo.toml 声明输出类型为 `cdylib`。iOS 构建现保留动态链接，并在应用中附带 LGPLv3 文本和固定 2.6.4-DM 源码 ZIP。Mac 构建时审计动态库 install name 与主程序引用。该链接路径尚未在 Rust iOS target 或 Xcode 上实编译。

Windows 上尝试 `cargo +stable check --locked -p easytier-ffi` 未通过。未提供 protoc 时，prost 构建脚本停止；提供 protoc 29.3 后又遇到 Windows descriptor 输出路径错误和 bindgen 找不到 libclang。此结果不能证明 Rust FFI 源码错误，也不能替代 Mac iOS target 编译，构建依赖预检现会提前报告 protoc、Rust 和 Apple 工具缺失。

检查完整宿主入口时发现 SwiftUI 账号环境对象被同名闭包参数遮蔽，现已改名并增加 `python ios/tests/check-host-wiring.py` 静态回归检查。该检查仅确认桥接源代码名称和注入点，不替代 Swift/Objective-C 编译。

## Java 8 Zero 来源复核

已将构建脚本切换到 PojavLauncher 发布的 iOS ARM64 Zero 包。核对了对应 OpenJDK 源码提交、压缩包 SHA-256、归档路径，以及 JVM、JLI 和 libffi 均为 iOS ARM64 Mach-O。`python ios/tests/check-zero-runtime.py` 在 Windows 通过。该检查只验证归档和二进制格式，不代表 iOS 运行验证。
